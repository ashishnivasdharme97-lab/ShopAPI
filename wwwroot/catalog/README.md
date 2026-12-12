# Product catalog images

Each numbered image matches the stable ID in `ProductCatalogSeed`. Licensed
Wikimedia Commons photographs are stored as numbered JPEGs. Their creators,
licenses, license links, and source pages are recorded in `ATTRIBUTION.csv`.
The product catalog API returns this attribution with every photo URL; clients
should keep the credit and source links available when displaying a photo.
The coconut-trees, bee, and fries-with-ketchup images are retained only as
source records; they are not assigned to catalog products.

The original numbered SVG illustrations remain as a fallback for catalog items
without a verified photo. Inventory products do not treat these SVG
illustrations as photographs.

Static catalog files are served from `/catalog/`; uploaded product photos are
served from `/images/`. Local development defaults uploads to
`wwwroot/images`. For Render deployments, attach a persistent disk mounted at
`/var/data` and set `ProductImages__StoragePath=/var/data/shopapi-images`.
On startup, existing files from `wwwroot/images` are copied to the configured
storage directory if a file with the same name is not already present. Files
that were already lost from an ephemeral deployment cannot be reconstructed.

Set `ProductImages__PublicBaseUrl` to the public API origin if it differs from
`ProductCatalog__ImageBaseUrl`. If neither is configured, product image URLs
use the current request origin.

To check the image URLs returned by a running, authenticated store API, set
`SHOPAPI_BASE_URL`, `SHOPAPI_TOKEN`, and `SHOPAPI_STORE_ID` in the current
PowerShell session and run `.\tools\verify-product-images.ps1` from the
repository root. The report checks same-origin image GET status and MIME type;
it does not fetch image URLs on other hosts.
