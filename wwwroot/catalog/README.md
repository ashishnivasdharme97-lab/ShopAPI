# Product catalog images

Each numbered image matches the stable ID in `ProductCatalogSeed`. Verified
Wikimedia Commons photographs are stored as numbered JPEGs. Their creators,
licenses, license links, and source pages are recorded in `ATTRIBUTION.csv`.
The product catalog API returns this attribution with every photo URL; clients
should keep the credit and source links available when displaying a photo.

The original numbered SVG illustrations remain as a fallback for catalog items
without a verified photo. Static files are served from `/catalog/`. If the
assets are moved to a CDN, configure `ProductCatalog:ImageBaseUrl` (or
`ProductCatalog__ImageBaseUrl` in the hosting environment) to that CDN's
absolute HTTP(S) base URL.
