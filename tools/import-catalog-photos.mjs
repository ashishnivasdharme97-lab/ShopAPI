import { createHash } from "node:crypto";
import { readFile, readdir, rename, writeFile } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const scriptDirectory = path.dirname(fileURLToPath(import.meta.url));
const repositoryRoot = path.resolve(scriptDirectory, "..");
const seedPath = path.join(repositoryRoot, "Models", "ProductCatalogItem.cs");
const catalogPath = path.join(repositoryRoot, "wwwroot", "catalog");
const creditsPath = path.join(catalogPath, "ATTRIBUTION.csv");
const creditSourcePath = path.join(
  repositoryRoot,
  "Models",
  "ProductCatalogPhotoCredits.cs",
);
const userAgent =
  "ShopAPI catalog photo importer (https://github.com/ashishnivasdharme97-lab/ShopAPI)";
const legumeIds = new Set([11, 12, 13, 14, 15, 16, 17, 18, 19]);

const searchOverrides = new Map([
  [1, "uncooked rice grains"],
  [2, "wheat flour atta"],
  [3, "maida flour"],
  [4, "besan gram flour chickpea flour powder"],
  [5, "raw semolina rava suji"],
  [6, "flattened rice poha"],
  [7, "sago pearls sabudana"],
  [8, "pearl millet grain bajra"],
  [9, "sorghum flour jowar"],
  [10, "maize flour corn flour"],
  [11, "toor dal arhar dal split pigeon peas"],
  [12, "moong dal mung beans"],
  [13, "masoor dal red lentils"],
  [14, "chana dal split chickpeas"],
  [15, "urad dal black gram"],
  [16, "raw dry chickpeas kabuli chana"],
  [17, "dry black chickpeas kala chana"],
  [20, "peanuts groundnuts"],
  [22, "jaggery gur"],
  [24, "tea leaves chai"],
  [26, "cooking oil bottle"],
  [37, "rusk bread toast"],
  [38, "dry uncooked instant noodles"],
  [42, "dry red chili powder"],
  [47, "black pepper peppercorn piper nigrum"],
  [48, "whole cardamom pods elaichi"],
  [50, "cinnamon sticks quills"],
  [54, "tamarind fruit pods pulp"],
  [60, "ginger root"],
  [41, "turmeric powder haldi"],
  [42, "red chili powder"],
  [43, "coriander powder"],
  [44, "cumin seeds jeera"],
  [45, "mustard seeds"],
  [50, "cinnamon sticks"],
  [54, "tamarind pods"],
  [56, "onion vegetable"],
  [57, "potato vegetable"],
  [58, "tomato vegetable"],
  [59, "garlic bulbs"],
  [60, "ginger root"],
  [65, "cashew nuts"],
  [69, "coconut"],
  [71, "pickle jar"],
  [85, "laundry detergent powder"],
  [87, "dishwashing liquid bottle"],
  [89, "bar soap"],
  [90, "shampoo bottle"],
  [91, "toothpaste tube"],
  [92, "toothbrush"],
  [101, "apple fruit"],
  [102, "banana fruit"],
  [103, "orange fruit"],
  [104, "mango fruit"],
  [105, "grapes fruit"],
  [106, "pomegranate fruit"],
  [107, "guava fruit"],
  [108, "papaya fruit"],
  [109, "watermelon fruit"],
  [110, "pineapple fruit"],
  [112, "cucumber vegetable"],
  [113, "carrot vegetable"],
  [114, "beetroot vegetable"],
  [115, "cabbage vegetable"],
  [116, "cauliflower vegetable"],
  [117, "brinjal eggplant vegetable"],
  [118, "okra bhindi vegetable"],
  [119, "spinach leaves"],
  [121, "bottle gourd vegetable"],
  [127, "drumstick moringa vegetable"],
  [128, "curry leaves"],
  [157, "oats grain"],
  [160, "pav bread"],
  [170, "popcorn"],
  [191, "LED light bulb"],
  [192, "AA battery"],
  [195, "incense sticks agarbatti"],
  [200, "notebook"],
]);

const seedText = await readFile(seedPath, "utf8");
const items = Array.from(
  seedText.matchAll(
    /new\(\)\s*\{\s*Id\s*=\s*(\d+),\s*EnglishName\s*=\s*"([^"]+)",\s*MarathiName\s*=\s*"([^"]+)"/g,
  ),
  (match) => ({
    id: Number(match[1]),
    englishName: match[2],
    marathiName: match[3],
  }),
);

if (items.length !== 200) {
  throw new Error(`Expected 200 catalog items; found ${items.length}.`);
}

const argumentsByName = new Map(
  process.argv.slice(2).map((argument) => {
    const [name, value] = argument.replace(/^--/, "").split("=");
    return [name, value ?? ""];
  }),
);
const requestedId = Number(argumentsByName.get("id") || 0);
const limit = Number(argumentsByName.get("limit") || 0);
let selectedItems = items;
if (requestedId > 0) {
  selectedItems = items.filter((item) => item.id === requestedId);
} else if (limit > 0) {
  selectedItems = items.slice(0, limit);
}

if (requestedId > 0 && selectedItems.length !== 1) {
  throw new Error(`Catalog item ${requestedId} was not found.`);
}

let credits = [];
try {
  const existingCsv = await readFile(creditsPath, "utf8");
  credits = parseCsv(existingCsv);
} catch (error) {
  if (error.code !== "ENOENT") throw error;
}
await persistCreditSource(creditSourcePath, credits);

const seenHashes = new Set();
const existingFiles = await readdir(catalogPath);
for (const file of existingFiles.filter((name) => name.endsWith(".jpg"))) {
  const hash = createHash("sha256")
    .update(await readFile(path.join(catalogPath, file)))
    .digest("hex");
  seenHashes.add(hash);
}

const creditIds = new Set(credits.map((credit) => Number(credit.Id)));
const missingIds = [];

for (const item of selectedItems) {
  const imageFile = `${String(item.id).padStart(4, "0")}.jpg`;
  const imagePath = path.join(catalogPath, imageFile);
  if (creditIds.has(item.id) && existingFiles.includes(imageFile)) {
    console.log(`Skipping ${item.englishName}: photo already imported.`);
    continue;
  }

  const searchTerm =
    searchOverrides.get(item.id) ??
    `${item.englishName.replace(/\([^)]*\)/g, "").trim()}${
      item.id >= 101 && item.id <= 129 ? " food" : ""
    }`;
  const parameters = new URLSearchParams({
    action: "query",
    generator: "search",
    gsrsearch: searchTerm,
    gsrnamespace: "6",
    gsrlimit: "30",
    prop: "imageinfo",
    iiprop: "url|extmetadata|mime",
    iiurlwidth: "640",
    format: "json",
  });

  let response;
  try {
    response = await requestJson(
      `https://commons.wikimedia.org/w/api.php?${parameters.toString()}`,
    );
  } catch (error) {
    console.warn(`Search failed for ${item.englishName}: ${error.message}`);
    missingIds.push(item.id);
    await delay(1000);
    continue;
  }
  await delay(500);

  const candidates = Object.values(response.query?.pages ?? {}).sort(
    (first, second) => first.index - second.index,
  );
  let imported = false;
  const relevanceTerms = getRelevanceTerms(item, searchTerm);

  for (const candidate of candidates) {
    const imageInfo = candidate.imageinfo?.[0];
    if (!imageInfo || imageInfo.mime !== "image/jpeg") continue;
    if (!isRelevantPhoto(candidate.title, relevanceTerms, item.id)) continue;
    if (isDisallowedPhotoTitle(candidate.title, item.id)) continue;

    const metadata = imageInfo.extmetadata ?? {};
    const license = metadataValue(metadata, "LicenseShortName");
    if (!isAllowedLicense(license)) continue;

    let thumbUrl;
    try {
      thumbUrl = new URL(imageInfo.thumburl);
    } catch {
      continue;
    }
    if (
      thumbUrl.protocol !== "https:" ||
      !["thumb.wikimedia.org", "upload.wikimedia.org"].includes(thumbUrl.hostname)
    ) {
      continue;
    }

    try {
      const imageResponse = await fetch(thumbUrl, {
        headers: { "User-Agent": userAgent },
        signal: AbortSignal.timeout(30000),
      });
      if (!imageResponse.ok) {
        throw new Error(`Image request returned HTTP ${imageResponse.status}.`);
      }

      const contentType = imageResponse.headers
        .get("content-type")
        ?.split(";")[0]
        .toLowerCase();
      const bytes = Buffer.from(await imageResponse.arrayBuffer());
      if (
        contentType !== "image/jpeg" ||
        bytes.length < 4096 ||
        bytes.length > 8 * 1024 * 1024 ||
        bytes[0] !== 0xff ||
        bytes[1] !== 0xd8
      ) {
        throw new Error("Commons did not return a usable JPEG thumbnail.");
      }

      const hash = createHash("sha256").update(bytes).digest("hex");
      if (seenHashes.has(hash)) continue;

      await writeFile(imagePath, bytes, { flag: "wx" });
      seenHashes.add(hash);
      existingFiles.push(imageFile);
      credits.push({
        Id: String(item.id),
        EnglishName: item.englishName,
        MarathiName: item.marathiName,
        ImageFile: imageFile,
        FileTitle: candidate.title.replace(/^File:\s*/, ""),
        Creator: metadataValue(metadata, "Artist"),
        License: license,
        LicenseUrl: metadataValue(metadata, "LicenseUrl"),
        SourceUrl: imageInfo.descriptionurl,
      });
      creditIds.add(item.id);
      await persistCredits(creditsPath, credits);
      await persistCreditSource(creditSourcePath, credits);

      console.log(
        `Imported ${item.englishName}: ${candidate.title} (${license}).`,
      );
      imported = true;
      break;
    } catch (error) {
      console.warn(`Skipped photo for ${item.englishName}: ${error.message}`);
    }
    await delay(500);
  }

  if (!imported) {
    console.warn(
      `No distinct, commercially usable JPEG photo found for ${item.englishName}.`,
    );
    missingIds.push(item.id);
  }
  await delay(500);
}

const remaining = selectedItems
  .filter((item) => !creditIds.has(item.id))
  .map((item) => item.id);
console.log(`Photos with recorded credits: ${credits.length}`);
if (remaining.length > 0) {
  console.log(`Items still needing photos: ${remaining.join(", ")}`);
}

function isAllowedLicense(license) {
  const normalized = license.toLowerCase();
  if (normalized.includes("cc0") || normalized.includes("public domain")) {
    return true;
  }
  const creativeCommons =
    normalized.includes("cc by") || normalized.includes("cc-by");
  const restricted = /\b(nc|nd)\b/.test(normalized);
  return creativeCommons && !restricted;
}

function getRelevanceTerms(item, searchTerm) {
  const stopWords = new Set([
    "and",
    "food",
    "fresh",
    "indian",
    "instant",
    "item",
    "packaged",
    "photo",
    "product",
    "whole",
  ]);
  const text = `${item.englishName} ${searchTerm}`
    .replace(/\([^)]*\)/g, " ")
    .toLowerCase();
  return [
    ...new Set(
      text
        .split(/[^a-z0-9]+/)
        .filter((term) => term.length > 2 && !stopWords.has(term)),
    ),
  ];
}

function isRelevantPhoto(title, terms, itemId) {
  const normalizedTitle = title.toLowerCase();
  if (itemId === 42) {
    return (
      /\b(red )?chili\b|\b(red )?chilli\b/i.test(normalizedTitle) &&
      /\b(powder|spice)\b/i.test(normalizedTitle)
    );
  }
  if (itemId === 47) {
    return /\b(black pepper|peppercorns?|piper nigrum)\b/i.test(normalizedTitle);
  }
  if (itemId === 37) {
    return (
      /\brusk\b/i.test(normalizedTitle) &&
      /\b(bread|toast|biscuit|bakery|baked|food)\b/i.test(normalizedTitle)
    );
  }
  if (itemId === 38) {
    return (
      /\bnoodles?\b/i.test(normalizedTitle) &&
      /\b(dry|uncooked|raw|instant|packet)\b/i.test(normalizedTitle)
    );
  }
  if (itemId === 50) {
    return (
      /\bcinnamon\b/i.test(normalizedTitle) &&
      /\b(sticks?|quills?|powder)\b/i.test(normalizedTitle)
    );
  }
  if (itemId === 54) {
    return (
      /\btamarind\b/i.test(normalizedTitle) &&
      /\b(fruits?|pods?|pulp|seeds?)\b/i.test(normalizedTitle)
    );
  }
  return terms.some((term) =>
    new RegExp(`\\b${escapeRegExp(term)}s?\\b`, "i").test(normalizedTitle),
  );
}

function isDisallowedPhotoTitle(title, itemId) {
  const normalizedTitle = title.toLowerCase();
  if (
    /\b(logo|icon|diagram|map|chart|symbol|illustration|coat of arms|field|fields|paddy|terrace|landscape|factory|refinery|making|production|plantation|agriculture|portrait|actor|painting|artwork|museum|gallery|art fair|art exhibition|still life|recipe|dish|cooked|fry|fried|chillas?|cheelas?|roti|flatbread|idlis?|upma|halwa|sprout|sprouts|pod|pods|pack|package|packaging|packet|sack|brand|label|market|lamps?|altar|filter|salt pans|salt flats?|salar|uyuni|grain fill|advertisement|advertising|poster|sampler|worker|workers|plate|soup|sauce|curry|salad|transport|camel|caravan|courthouse|monument|texas|footbridge|omelettes?|juergens|jürgens|dean rusk|lyndon|cabinet room|hummus|concert|tree|preparation)\b/i.test(
      normalizedTitle,
    )
  ) {
    return true;
  }

  if (itemId === 48 && /\b(buns?|cakes?|pastries?)\b/i.test(normalizedTitle)) {
    return true;
  }

  if (itemId !== 51 && /\bmasala\b/i.test(normalizedTitle)) return true;

  if (
    legumeIds.has(itemId) &&
    /\b(moth|insect|butterfly|mix|mixed|mixture)\b/i.test(normalizedTitle)
  ) {
    return true;
  }

  return (
    itemId === 38 &&
    (/\bnoodles?\s+\d+\b/i.test(normalizedTitle) ||
      /\b(hot|spicy|omelette|omelet)\b/i.test(normalizedTitle))
  );
}

function escapeRegExp(value) {
  return value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

function metadataValue(metadata, key) {
  const value = metadata[key]?.value;
  if (typeof value !== "string") return "";
  return decodeHtml(value.replace(/<[^>]*>/g, " "))
    .replace(/\s+/g, " ")
    .trim();
}

function decodeHtml(value) {
  return value
    .replace(/&nbsp;/g, " ")
    .replace(/&#160;/g, " ")
    .replace(/&amp;/g, "&")
    .replace(/&quot;/g, '"')
    .replace(/&#39;/g, "'")
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">");
}

async function requestJson(url) {
  for (let attempt = 1; attempt <= 3; attempt += 1) {
    try {
      const response = await fetch(url, {
        headers: {
          Accept: "application/json",
          "User-Agent": userAgent,
        },
        signal: AbortSignal.timeout(30000),
      });
      if (response.ok) return await response.json();
      if (attempt === 3) {
        throw new Error(`Commons search returned HTTP ${response.status}.`);
      }
    } catch (error) {
      if (attempt === 3) throw error;
    }
    await delay(2 ** attempt * 1000);
  }
  throw new Error("Commons search failed.");
}

async function persistCredits(filePath, rows) {
  const columns = [
    "Id",
    "EnglishName",
    "MarathiName",
    "ImageFile",
    "FileTitle",
    "Creator",
    "License",
    "LicenseUrl",
    "SourceUrl",
  ];
  const lines = [
    columns.join(","),
    ...rows
      .sort((first, second) => Number(first.Id) - Number(second.Id))
      .map((row) => columns.map((column) => csvValue(row[column])).join(",")),
  ];
  const temporaryPath = `${filePath}.tmp`;
  await writeFile(temporaryPath, `${lines.join("\r\n")}\r\n`, "utf8");
  await rename(temporaryPath, filePath);
}

async function persistCreditSource(filePath, rows) {
  const entries = rows
    .sort((first, second) => Number(first.Id) - Number(second.Id))
    .map((row) => {
      const creator = row.Creator
        ? `Photo by ${row.Creator} - ${row.License}`
        : `Wikimedia Commons · ${row.License}`;
      return `      [${Number(row.Id)}] = new(${csharpString(creator)}, ${csharpString(
        row.LicenseUrl,
      )}, ${csharpString(row.SourceUrl)}),`;
    });
  const source = [
    "namespace ShopAPI.Models;",
    "",
    "internal sealed record ProductCatalogPhotoCredit(",
    "    string Attribution,",
    "    string LicenseUrl,",
    "    string SourceUrl);",
    "",
    "internal static class ProductCatalogPhotoCredits",
    "{",
    "    private static readonly IReadOnlyDictionary<int, ProductCatalogPhotoCredit> Credits =",
    "        new Dictionary<int, ProductCatalogPhotoCredit>",
    "        {",
    ...entries,
    "        };",
    "",
    "    public static bool TryGet(int id, out ProductCatalogPhotoCredit? credit) =>",
    "        Credits.TryGetValue(id, out credit);",
    "}",
    "",
  ].join("\r\n");
  await writeFile(filePath, source, "utf8");
}

function csharpString(value) {
  return JSON.stringify(String(value ?? ""));
}

function csvValue(value) {
  return `"${String(value ?? "").replaceAll('"', '""')}"`;
}

function parseCsv(csv) {
  const rows = [];
  const lines = csv.trim().split(/\r?\n/);
  if (lines.length < 2) return rows;
  const columns = parseCsvLine(lines[0]);
  for (const line of lines.slice(1)) {
    const values = parseCsvLine(line);
    rows.push(
      Object.fromEntries(columns.map((column, index) => [column, values[index]])),
    );
  }
  return rows;
}

function parseCsvLine(line) {
  const values = [];
  let value = "";
  let quoted = false;
  for (let index = 0; index < line.length; index += 1) {
    const character = line[index];
    if (character === '"' && quoted && line[index + 1] === '"') {
      value += '"';
      index += 1;
    } else if (character === '"') {
      quoted = !quoted;
    } else if (character === "," && !quoted) {
      values.push(value);
      value = "";
    } else {
      value += character;
    }
  }
  values.push(value);
  return values;
}

function delay(milliseconds) {
  return new Promise((resolve) => setTimeout(resolve, milliseconds));
}
