$ErrorActionPreference = "Stop"

$baseUrl = $env:SHOPAPI_BASE_URL
$token = $env:SHOPAPI_TOKEN
$storeId = $env:SHOPAPI_STORE_ID

if ([string]::IsNullOrWhiteSpace($baseUrl) -or
    [string]::IsNullOrWhiteSpace($token) -or
    [string]::IsNullOrWhiteSpace($storeId)) {
    throw "Set SHOPAPI_BASE_URL, SHOPAPI_TOKEN, and SHOPAPI_STORE_ID in the current shell."
}

$baseUri = [Uri]($baseUrl.TrimEnd("/") + "/")
$headers = @{
    Authorization = "Bearer $token"
    "X-Store-Id" = $storeId
}
$productsUri = [Uri]::new($baseUri, "api/product")
$products = Invoke-RestMethod -Method Get -Uri $productsUri -Headers $headers
$results = foreach ($product in @($products)) {
    $imageValue = [string]$product.productImage
    if ([string]::IsNullOrWhiteSpace($imageValue)) {
        [pscustomobject]@{
            ProductId = $product.id
            ProductName = $product.productName
            Status = "NoPhoto"
            HttpStatus = ""
            ContentType = ""
            ImageUrl = ""
        }
        continue
    }

    $imageUri = $null
    if (-not [Uri]::TryCreate($imageValue, [UriKind]::Absolute, [ref]$imageUri)) {
        $imageUri = [Uri]::new($baseUri, $imageValue.TrimStart("/"))
    }

    if (-not $imageUri.GetLeftPart([UriPartial]::Authority).Equals(
            $baseUri.GetLeftPart([UriPartial]::Authority),
            [StringComparison]::OrdinalIgnoreCase)) {
        [pscustomobject]@{
            ProductId = $product.id
            ProductName = $product.productName
            Status = "ExternalNotFetched"
            HttpStatus = ""
            ContentType = ""
            ImageUrl = $imageUri.AbsoluteUri
        }
        continue
    }

    try {
        $response = Invoke-WebRequest `
            -Method Get `
            -Uri $imageUri `
            -Headers $headers `
            -TimeoutSec 30 `
            -UseBasicParsing
        $httpStatus = [int]$response.StatusCode
        $contentType = [string]$response.Headers["Content-Type"]
        $mediaType = ($contentType -split ";")[0].Trim().ToLowerInvariant()

        $status = if ($httpStatus -eq 200 -and
                      $mediaType -in @("image/jpeg", "image/png")) {
            "OK"
        }
        elseif ($mediaType -eq "image/svg+xml") {
            "SvgNotPhoto"
        }
        else {
            "InvalidImageResponse"
        }
    }
    catch {
        $httpStatus = ""
        if ($_.Exception.Response -and $_.Exception.Response.StatusCode) {
            $httpStatus = [int]$_.Exception.Response.StatusCode
        }
        $contentType = ""
        $status = "RequestFailed"
    }

    [pscustomobject]@{
        ProductId = $product.id
        ProductName = $product.productName
        Status = $status
        HttpStatus = $httpStatus
        ContentType = $contentType
        ImageUrl = $imageUri.AbsoluteUri
    }
}

$results | Sort-Object ProductId | Format-Table -AutoSize
$results |
    Group-Object Status |
    Sort-Object Name |
    ForEach-Object { "{0}: {1}" -f $_.Name, $_.Count }
