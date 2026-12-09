# Product catalog illustrations

The 200 SVG product illustrations in this directory were created specifically
for ShopAPI. They are original project assets, not third-party photographs or
hotlinked images, and require no third-party attribution. Each numbered SVG
corresponds to the product with the same stable ID in `ProductCatalogSeed`.

The images are served as static files at `/catalog/{id:0000}.svg`. If the
assets are moved to a CDN, configure `ProductCatalog:ImageBaseUrl` (or
`ProductCatalog__ImageBaseUrl` in the hosting environment) to that CDN's
absolute HTTPS base URL.
