# FCM Notifications

## Existing architecture

- ASP.NET Core targets .NET 8 and uses EF Core 8 with PostgreSQL/Npgsql.
- Product requests are stored in the existing `ProductRequests` table. `UserId` is nullable.
- Notifications use the existing `Notifications` table. User history is scoped by the authenticated user's ID and selected store; global festival broadcasts have no user recipient.
- JWT bearer validation is wired in `Program.cs`, but there is no active authentication controller in this project. `AuthController.cs.bak` is not compiled and must not be re-enabled as-is: it accepts plaintext passwords and has no secure admin provisioning flow.
- Product-request moderation routes were previously anonymous. They now require an Admin JWT. Notification and device-token APIs require a User or Admin JWT.
- Product creation and category create/update/delete now require an Admin JWT; catalog reads and sales routes are unchanged.
- Product approval changes request status and notifies the authenticated customer who submitted it. A request has no catalog price or category; its requested quantity is demand, not verified stock. Therefore approval does not create an inventory item.

## Database changes

The `AddFcmNotificationOutbox` migration adds:

- `DeviceTokens`, linked to `Users`, with a unique SHA-256 token hash and active state.
- `NotificationOutboxMessages`, one delivery job per notification/device token or store topic, with retries and invalid-token cancellation.
- Nullable unique `ProductRequests.IdempotencyKey` and `Notifications.EventKey` columns.

The `AddNotificationMetadata` migration adds nullable `Title`, `RequestId`, and `ReadAtUtc` columns to existing notifications, so existing rows remain valid. The existing `CreatedAt` column is stored in UTC and exposed as `createdAtUtc` in notification responses.

The `AddFestivalSchedules` migration adds `FestivalSchedules` for Admin-managed Maharashtra festival names/dates. Festival dates are stored as PostgreSQL `date` values.

The `AnonymousFcmBroadcast` migration makes notification recipients optional and permits outbox rows to target an FCM topic instead of a stored device token.

The existing `Notifications` and `ProductRequests` tables are reused. The API currently runs `Database.Migrate()` on startup, so Render applies the migration during deployment. To apply locally, run `dotnet ef database update` with a development PostgreSQL connection.

The `AddProductReservations` migration adds store-scoped customer pickup reservations. The `AddProductReservationPushMetadata` migration stores a customer-name snapshot and adds optional notification type/reservation ID metadata. Reservation updates remain separate from `ProductRequests`.

## API contract

All protected routes require `Authorization: Bearer <JWT>`. User identity is read from the validated JWT `NameIdentifier`/`sub` claim; request bodies cannot choose a recipient or role.

| Method | Route | Authorization | Purpose |
| --- | --- | --- | --- |
| `POST` | `/api/device-tokens/register` | `User` or `Admin` | Register/refresh the caller's FCM token |
| `DELETE` | `/api/device-tokens/unregister` | `User` or `Admin` | Deactivate the caller's FCM token |
| `GET` | `/api/notification/my` | `User` or `Admin` | Get only the caller's notification history |
| `PUT` | `/api/notification/read/{id}` | `User` or `Admin` | Mark only the caller's notification as read |
| `PUT` | `/api/notification/read` | `User` or `Admin` | Mark all the caller's unread notifications in the selected store as read |
| `POST` | `/api/stores/{storeId}/join-request` | Authenticated user | Request to join a shop; notify that shop's owner/admin |
| `POST` | `/api/product-reservations` | Store `Customer` | Create a pickup reservation for the selected `X-Store-Id` |
| `GET` | `/api/product-reservations/my` | Store `Customer` | List the caller's reservations in the selected store |
| `GET` | `/api/product-reservations/shop` | `ShopOwner` or `Admin` | List reservations for the selected store |
| `PUT` | `/api/product-reservations/{id}/accept` | `ShopOwner` or `Admin` | Accept a pending reservation and set estimated ready time |
| `PUT` | `/api/product-reservations/{id}/reject` | `ShopOwner` or `Admin` | Reject a pending reservation with an optional reason |
| `PUT` | `/api/product-reservations/{id}/ready` | `ShopOwner` or `Admin` | Mark an accepted reservation ready for pickup |
| `POST` | `/api/ProductRequest` | `User` or `Admin` | Save a request and notify that store's owner/admin |
| `GET` | `/api/ProductRequest/admin/requests` | `Admin` | List pending requests |
| `GET` | `/api/ProductRequest/admin/pending` | `Admin` | List pending requests (existing alias) |
| `GET` | `/api/ProductRequest/admin/history` | `Admin` | List processed requests |
| `PUT` | `/api/ProductRequest/approve/{id}` | `Admin` | Approve a pending request and notify only its associated user |
| `PUT` | `/api/ProductRequest/reject/{id}` | `Admin` | Reject a pending request and notify only its associated user |
| `GET` | `/api/festivals` | `Admin` | List configured festival dates |
| `GET` | `/api/festivals/{id}` | `Admin` | Get a configured festival |
| `POST` | `/api/festivals` | `Admin` | Add a festival name/date |
| `PUT` | `/api/festivals/{id}` | `Admin` | Update a festival name/date |
| `DELETE` | `/api/festivals/{id}` | `Admin` | Deactivate a festival schedule |

### Register or refresh a device token

Request:

```http
POST /api/device-tokens/register
Authorization: Bearer <user-jwt>
Content-Type: application/json
```

```json
{
  "token": "<FCM registration token>"
}
```

Response `200`:

```json
{
  "message": "FCM token registered."
}
```

Invalid length/format returns `400`; missing/invalid authentication or a user ID absent from `Users` returns `401`. A token is unique across users; registering a refreshed/shared token attaches it to the currently authenticated user. The response never returns the stored token.

### Unregister a device token

Request:

```http
DELETE /api/device-tokens/unregister
Authorization: Bearer <user-jwt>
Content-Type: application/json
```

```json
{
  "token": "<FCM registration token>"
}
```

Response `204` whether the caller's token existed or was already inactive. A caller cannot deactivate another user's token.

### Read and mark notifications

`GET /api/notification/my` returns `200` with the caller's notifications for the selected store, newest first. Rows include `id`, `userId`, `storeId`, `type`, `title`, `message`, `requestId`, `reservationId`, `createdAtUtc`, `isRead`, and `readAtUtc`. Unread rows have `isRead: false` and `readAtUtc: null`. Product-request and shop-join notifications use `requestId`; reservation notifications use `reservationId`.

`PUT /api/notification/read/{id}` returns `200` with `{"message":"Notification marked as read."}` for the caller's notification, or `404` when it does not exist or belongs to another user.

`PUT /api/notification/read` marks all unread notifications belonging to the caller in the selected store as read and returns `updatedCount`. Both read operations set `readAtUtc` using server UTC time. Calls are tenant-scoped; a user cannot read another user's or another store's notification.

Unauthenticated calls return `401`; an authenticated role outside `User`/`Admin` returns `403`.

### Product reservation events

The reservation API requires a Bearer JWT and `X-Store-Id`. The caller's identity and store membership come from the validated JWT and active membership; customer IDs are never accepted from the request body. List responses are JSON arrays scoped to the selected store.

Create a reservation with `POST /api/product-reservations`:

```json
{
  "productName": "Amul Butter",
  "quantity": 2,
  "requestedPickupAt": "2026-11-29T18:00:00+05:30",
  "note": "Optional note"
}
```

The response is `201 Created`. The shopkeeper can accept with `PUT /api/product-reservations/{id}/accept` and `{"estimatedReadyAt":"2026-11-29T17:30:00+05:30"}`, reject with `PUT /api/product-reservations/{id}/reject` and an optional `{"reason":"..."}` body, then mark an accepted item ready using `PUT /api/product-reservations/{id}/ready` without a body.

Valid status changes are `Pending` to `Accepted` or `Rejected`, and `Accepted` to `Ready`; other transitions return `409`. Reservation times are stored and returned as UTC `DateTimeOffset` values. Customer-facing responses include `customerName`, `requestedPickupAt`, `estimatedReadyAt`, and optional `reason`.

Creating a reservation notifies active ShopOwner/Admin/Staff members of that store. Accepted, rejected, ready, and picked-up events notify the customer who created the reservation. Each event creates user/store-scoped notification and outbox rows. FCM data includes `type`, `notificationType`, `reservationId`, `storeId`, `notificationId`, and `eventKey` as strings so the Flutter app can navigate to the correct store and reservation. Delivery uses the existing registered device tokens and outbox worker.

### Product request events

Request:

```http
POST /api/ProductRequest
Content-Type: application/json
Idempotency-Key: <stable-unique-request-key>
```

```json
{
  "productName": "Amul Cheese",
  "description": "200 g pack",
  "requestedBy": 1,
  "quantity": 2
}
```

`userId` and `role` in a body are ignored. A User/Admin JWT is required; the request owner is taken from its user-ID claim. On creation, active ShopOwner/Admin members of the selected store are notified. A successful response is `200` with a `requestId` and `status`. Invalid name/quantity or malformed idempotency key returns `400`.

Use the same `Idempotency-Key` for retries. Replays return the original request ID/status and do not create another request or notification. The header remains optional for backward compatibility; without it, the server cannot distinguish a retry from a separate identical request.

Approving/rejecting a pending request returns `200` and notifies only the customer who submitted it. Requests already processed return `409`; nonexistent IDs return `404`. FCM data includes `type: "product_request"`, `requestId`, `storeId`, `notificationId`, and `eventKey` as strings.

### Shop-join request notifications

Submitting `POST /api/stores/{storeId}/join-request` or the existing join-by-code flow creates a user/store-scoped notification for each active ShopOwner/Admin member of that shop. FCM data includes `type: "shop_join_request"`, `requestId`, `storeId`, `notificationId`, and `eventKey`.

### Maharashtra festival reminders

There is no festival calendar in the existing project, so dates are not guessed or automatically seeded. An Admin must schedule the verified date for each festival/year using:

```http
POST /api/festivals
Authorization: Bearer <admin-jwt>
Content-Type: application/json
```

```json
{
  "name": "Ganesh Chaturthi",
  "festivalDate": "YYYY-MM-DD"
}
```

The API returns `201` with the created record; invalid/past dates return `400`, and a duplicate name/date returns `409`. Use `GET /api/festivals` to review entries, `PUT /api/festivals/{id}` to correct one, and `DELETE /api/festivals/{id}` to deactivate it (`204`). All schedule-management endpoints require an Admin JWT.

`FestivalReminderWorker` checks every 15 minutes using `Asia/Kolkata`. On the local calendar date exactly seven days before a scheduled festival, it queues one notification to that store's announcement topic. Event keys prevent repeated notification rows if the worker polls again. Schedule dates must be entered before the seven-day reminder date; there are no built-in Maharashtra holiday dates.

### Festival topic broadcasts

Festival announcements use the existing store-specific FCM topic. Flutter installs that should receive them must subscribe to the appropriate topic after Firebase initialization:

```dart
await FirebaseMessaging.instance.subscribeToTopic('kirana_store_announcements_<storeId>');
```

Topic subscription does not require the backend login or device-token APIs. Product requests, reservations, and shop-join requests use authenticated user-targeted notifications and registered device tokens; they are not sent to public topics.

Broadcast notification rows have no individual user recipient and are not returned by `GET /api/notification/my`.

## Firebase and Render

The Flutter Firebase configuration is client configuration, not a server credential. Never upload `google-services.json`, `GoogleService-Info.plist`, a service-account key, or a private key to Flutter, source control, or this repository.

1. In Firebase Console, select project `kirana-shop-app-be084`, open **Project settings > Service accounts**, and generate/download a Firebase Admin service-account key. Keep the downloaded file private; do not paste it into chat or commit it.
2. In Render, open the backend Web Service's **Environment** settings and add `FIREBASE_SERVICE_ACCOUNT_JSON` as a secret containing the complete service-account JSON. Alternatively add it as a Render Secret File and set `GOOGLE_APPLICATION_CREDENTIALS` to its absolute mounted path (Render Secret Files are mounted under `/etc/secrets/`).
3. Add `FIREBASE_PROJECT_ID=kirana-shop-app-be084` if you want to make the project explicit; this is not a credential.
4. Configure a newly rotated JWT signing key through Render as `JWT_SIGNING_KEY` (at least 32 bytes). Keep it separate from Firebase credentials and never use a development signing key in production. A previous key was committed in the repository history; assume it has been exposed, rotate it, and invalidate tokens signed with it.
5. Configure `ConnectionStrings__DefaultConnection` and `ShopSetup__ApiKey` as Render environment secrets. Do not put database credentials or API keys in `appsettings.json`.
6. Save changes and redeploy. Startup logs should say `Firebase Cloud Messaging initialized successfully.` If credentials are absent/invalid, startup logs a warning and the API remains available, but push delivery is disabled. Outbox jobs retry with backoff and resume after valid credentials are deployed; request/business writes still commit.
7. After deploying, check Render logs for Firebase initialization and PostgreSQL migration success. Register a device token, submit a product request, and verify both Admin notification history and the device push.

Use a service account with only the permissions needed to send Firebase Cloud Messaging messages. Rotate/revoke a key in Google Cloud if it is ever exposed. Never log the JSON, private key, or raw device token.

## Authentication limitation and safe testing

The backend validates JWTs but this project has no active, secure endpoint that issues them. Protected endpoints intentionally fail closed; do not add a temporary public route accepting `UserId`/`Role`, and do not enable `AuthController.cs.bak` as written.

For isolated development testing, seed test users with `User`/`Admin` roles through a trusted local database operation and use a separate development signing key with a trusted local JWT issuer/script to create short-lived tokens containing the seeded `NameIdentifier` and role claims. Keep this key and issuer off Render production. Before production use, implement a reviewed password-hash login/admin provisioning flow or validate Firebase Authentication ID tokens and map verified Firebase identities to database users. Use the resulting verified identity claims for all protected endpoints.

## Postman verification cases

Set `baseUrl`, `userToken`, `adminToken`, and `deviceToken` as local Postman variables. Obtain JWTs only through the trusted development process described above. Do not place service-account credentials or production JWT signing keys in Postman collections.

1. **Register token:** `POST {{baseUrl}}/api/device-tokens/register` with `Bearer {{userToken}}` and `{"token":"{{deviceToken}}"}` returns `200`. Repeat to verify refresh/upsert still has one token record.
2. **Invalid token:** send an empty, short, whitespace-containing, or oversized token; expect `400`.
3. **New product request:** submit `POST /api/ProductRequest` with a customer token and selected store; expect `200`, one notification for each active owner/admin, and pushes to their registered tokens when FCM is configured.
4. **Accepted request:** call `PUT /api/ProductRequest/approve/{requestId}` with `Bearer {{adminToken}}`; expect `200` and a notification/push only to the request's customer.
5. **Rejected request:** create another request, then call `PUT /api/ProductRequest/reject/{requestId}` with `Bearer {{adminToken}}`; expect `200` and a notification/push only to that request's customer.
6. **Expired/unregistered token:** register a real token, then revoke it in the device/FCM environment and trigger an event. The API business write still succeeds; worker logs show deactivation, and subsequent sends do not target the inactive token.
7. **Unauthorized moderation:** call `PUT /api/ProductRequest/approve/{id}` without a bearer token; expect `401`. With a valid User-role token, expect `403`.
8. **Cross-user history:** call `GET /api/notification/my` as user A and verify only A's records. Try `PUT /api/notification/read/{userBNotificationId}` as A; expect `404`.
9. **Duplicate prevention:** replay the same product-request POST with the same Idempotency-Key; expect the same `requestId` and only one notification event. Replaying a processed approval returns `409` and does not create another notification.
10. **Firebase unavailable/misconfigured:** remove the FCM secret or use an invalid secret in a non-production environment, then restart. API starts with a clear warning; product request/approval persistence remains functional; no push is sent. Restore the secret and redeploy to verify initialization.
11. **Festival reminder:** as Admin, `POST /api/festivals` with a verified date seven days ahead. On that date (within the 15-minute polling interval), each User with an active device token gets one notification/push; poll again and verify no duplicate notification appears.

Firebase delivery is at-least-once across process crashes: if Firebase accepts a push and the process dies before recording delivery, that outbox item may be retried. Database event keys prevent duplicate business notification rows and ordinary API retries; FCM does not provide an exactly-once delivery guarantee.

## Flutter integration

For private notifications, the Flutter app should initialize `firebase_core` and `firebase_messaging`, request notification permission where required, then register `getToken()` at `/api/device-tokens/register` using the authenticated API client. Listen to `onTokenRefresh` and register the refreshed token; call `/api/device-tokens/unregister` on logout. The selected store must be sent using the app's normal `X-Store-Id` header.

Load in-app notifications from `/api/notification/my`. Opening the notification module can call `PUT /api/notification/read` to mark that user's unread notifications in the selected store as read; individual notifications can still be marked with `PUT /api/notification/read/{id}`. Use the FCM `type`, `requestId`, `reservationId`, and `storeId` data values for navigation. Festival announcements may also be delivered through the store-specific topic.

Handle `FirebaseMessaging.onMessage` for foreground notifications and configure a top-level background message handler for background delivery. FCM registration alone does not authenticate the user; token registration must wait until the app has a verified backend identity token.

Flutter Web origins must be listed under `Cors:AllowedOrigins` (for example, environment variable `Cors__AllowedOrigins__0=https://your-web-app.example`). No browser origin is allowed unless explicitly configured; native Flutter clients are not affected by browser CORS.