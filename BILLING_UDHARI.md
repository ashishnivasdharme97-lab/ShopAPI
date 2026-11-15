# Bill and user-specific Udhari API

## Database migration

Apply the new migration to the configured PostgreSQL database after deploying the backend:

```powershell
dotnet ef database update
```

The migration adds a nullable `UserId`, idempotency key and request fingerprint to existing sales, plus the `Udharis` table. Nullable bill fields preserve historical sales; all new bills require an existing `userId`.

## Admin customer picker

`GET /api/users` requires an Admin bearer token and returns only registered customer accounts (not admins), without password fields:

```json
[
  {
    "id": 42,
    "name": "Customer Name",
    "email": "customer@example.com",
    "shopName": null
  }
]
```

Use the selected customer's `id` as `userId` in the bill request. Names are display-only and must not be used to resolve the account.

## Create a bill

`POST /api/Sales` requires an Admin bearer token. Generate one UUID `idempotencyKey` for a bill attempt and reuse that same key and payload for every retry.

```json
{
  "userId": 42,
  "idempotencyKey": "b9968f6e-c170-4b13-8878-9261eec9fe9c",
  "totalAmount": 1200.00,
  "paidAmount": 700.00,
  "udhariAmount": 500.00,
  "dueDate": "2026-11-30",
  "paymentMode": "Cash",
  "customerName": "Customer Name",
  "items": [
    {
      "productId": 7,
      "rate": 120.00,
      "quantity": 10,
      "amount": 1200.00
    }
  ]
}
```

A successful first request returns `201 Created` with a `Location` for `GET /api/Sales/{id}`:

```json
{
  "message": "Sale Added Successfully",
  "saleId": 123,
  "billNo": "BILL-638989200000000000",
  "userId": 42,
  "totalAmount": 1200.00,
  "paidAmount": 700.00,
  "remainingAmount": 500.00,
  "dueDate": "2026-11-30"
}
```

An identical retry returns the saved bill rather than creating another sale, stock update, Udhari entry, or notification. Reusing the key with a different request returns `409 Conflict`.

### Validation

- Caller must have the `Admin` role.
- `userId` must be a positive ID of an existing registered user; customer names are never used to resolve accounts.
- `idempotencyKey` must be non-empty and at most 100 characters. Keep it unchanged across retries.
- `totalAmount` must be positive; `paidAmount` and `udhariAmount` must be non-negative and add up exactly to `totalAmount`.
- If `udhariAmount` is greater than zero, `dueDate` is required as `YYYY-MM-DD`; no Udhari row or push notification is created when the balance is zero.
- At least one item is required. Each item must reference an existing product and have a positive quantity and non-negative rate/amount.

Invalid fields return `400` with a validation-problem response. A nonexistent registered user is reported as a `userId` validation error.

## User's Udhari list

`GET /api/Udhari/my` requires a `User` or `Admin` bearer token and only returns records belonging to the authenticated user. It returns an array such as:

```json
[
  {
    "id": 8,
    "userId": 42,
    "billId": 123,
    "billReference": "BILL-638989200000000000",
    "customerName": "Customer Name",
    "totalAmount": 1200.00,
    "paidAmount": 700.00,
    "remainingAmount": 500.00,
    "dueDate": "2026-11-30",
    "createdAt": "2026-11-15T07:00:00Z"
  }
]
```

The bill, Udhari row, in-app notification and per-device notification outbox are committed in one database transaction. Register an FCM token only after the user grants notification permission, and call the existing unregister endpoint if permission is revoked. Active FCM tokens are selected only for the bill's `userId`; missing tokens and the persisted bill/Udhari result are logged. FCM delivery errors are logged and retried by the existing notification outbox worker without rolling back the bill.
