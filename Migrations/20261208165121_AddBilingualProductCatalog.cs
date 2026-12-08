using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddBilingualProductCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductCatalogItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    EnglishName = table.Column<string>(type: "text", nullable: false),
                    MarathiName = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductCatalogItems", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "ProductCatalogItems",
                columns: new[] { "Id", "EnglishName", "MarathiName" },
                values: new object[,]
                {
                    { 1, "Rice", "तांदूळ" },
                    { 2, "Wheat Flour (Atta)", "गव्हाचे पीठ (आटा)" },
                    { 3, "Refined Flour (Maida)", "मैदा" },
                    { 4, "Gram Flour (Besan)", "बेसन" },
                    { 5, "Semolina (Rava)", "रवा" },
                    { 6, "Flattened Rice (Poha)", "पोहे" },
                    { 7, "Sago (Sabudana)", "साबुदाणा" },
                    { 8, "Millet (Bajra)", "बाजरी" },
                    { 9, "Jowar Flour", "ज्वारीचे पीठ" },
                    { 10, "Maize Flour", "मक्याचे पीठ" },
                    { 11, "Toor Dal", "तूर डाळ" },
                    { 12, "Moong Dal", "मूग डाळ" },
                    { 13, "Masoor Dal", "मसूर डाळ" },
                    { 14, "Chana Dal", "हरभरा डाळ" },
                    { 15, "Urad Dal", "उडीद डाळ" },
                    { 16, "Whole Chickpeas", "काबुली चणे" },
                    { 17, "Black Chickpeas", "काळे चणे" },
                    { 18, "Kidney Beans", "राजमा" },
                    { 19, "Green Peas", "हिरवे वाटाणे" },
                    { 20, "Groundnuts", "शेंगदाणे" },
                    { 21, "Sugar", "साखर" },
                    { 22, "Jaggery", "गूळ" },
                    { 23, "Salt", "मीठ" },
                    { 24, "Tea", "चहा" },
                    { 25, "Coffee", "कॉफी" },
                    { 26, "Cooking Oil", "खाद्यतेल" },
                    { 27, "Ghee", "तूप" },
                    { 28, "Butter", "लोणी" },
                    { 29, "Milk", "दूध" },
                    { 30, "Curd", "दही" },
                    { 31, "Paneer", "पनीर" },
                    { 32, "Cheese", "चीज" },
                    { 33, "Buttermilk", "ताक" },
                    { 34, "Eggs", "अंडी" },
                    { 35, "Bread", "ब्रेड" },
                    { 36, "Biscuits", "बिस्किटे" },
                    { 37, "Rusk", "टोस्ट" },
                    { 38, "Noodles", "नूडल्स" },
                    { 39, "Pasta", "पास्ता" },
                    { 40, "Vermicelli", "शेवया" },
                    { 41, "Turmeric Powder", "हळद पावडर" },
                    { 42, "Red Chili Powder", "लाल तिखट" },
                    { 43, "Coriander Powder", "धणे पावडर" },
                    { 44, "Cumin Seeds", "जिरे" },
                    { 45, "Mustard Seeds", "मोहरी" },
                    { 46, "Coriander Seeds", "धणे" },
                    { 47, "Black Pepper", "काळी मिरी" },
                    { 48, "Cardamom", "वेलची" },
                    { 49, "Cloves", "लवंग" },
                    { 50, "Cinnamon", "दालचिनी" },
                    { 51, "Garam Masala", "गरम मसाला" },
                    { 52, "Asafoetida (Hing)", "हिंग" },
                    { 53, "Fenugreek Seeds", "मेथी दाणे" },
                    { 54, "Tamarind", "चिंच" },
                    { 55, "Dry Coconut", "सुके खोबरे" },
                    { 56, "Onion", "कांदा" },
                    { 57, "Potato", "बटाटा" },
                    { 58, "Tomato", "टोमॅटो" },
                    { 59, "Garlic", "लसूण" },
                    { 60, "Ginger", "आले" },
                    { 61, "Green Chili", "हिरवी मिरची" },
                    { 62, "Lemon", "लिंबू" },
                    { 63, "Coriander Leaves", "कोथिंबीर" },
                    { 64, "Peanuts", "भुईमूग" },
                    { 65, "Cashews", "काजू" },
                    { 66, "Almonds", "बदाम" },
                    { 67, "Raisins", "मनुका" },
                    { 68, "Dates", "खजूर" },
                    { 69, "Coconut", "नारळ" },
                    { 70, "Honey", "मध" },
                    { 71, "Pickle", "लोणचे" },
                    { 72, "Papad", "पापड" },
                    { 73, "Ketchup", "टोमॅटो सॉस" },
                    { 74, "Jam", "जॅम" },
                    { 75, "Peanut Butter", "शेंगदाणा लोणी" },
                    { 76, "Chips", "चिप्स" },
                    { 77, "Namkeen", "नमकीन" },
                    { 78, "Chocolate", "चॉकलेट" },
                    { 79, "Toffee", "टॉफी" },
                    { 80, "Soft Drink", "शीतपेय" },
                    { 81, "Packaged Drinking Water", "पिण्याचे पॅकबंद पाणी" },
                    { 82, "Fruit Juice", "फळांचा रस" },
                    { 83, "Ice Cream", "आईस्क्रीम" },
                    { 84, "Instant Soup", "इन्स्टंट सूप" },
                    { 85, "Detergent Powder", "डिटर्जंट पावडर" },
                    { 86, "Laundry Soap", "कपडे धुण्याचा साबण" },
                    { 87, "Dishwashing Liquid", "भांडी धुण्याचे द्रव" },
                    { 88, "Dishwashing Bar", "भांडी धुण्याचा साबण" },
                    { 89, "Bathing Soap", "अंघोळीचा साबण" },
                    { 90, "Shampoo", "शॅम्पू" },
                    { 91, "Toothpaste", "टूथपेस्ट" },
                    { 92, "Toothbrush", "टूथब्रश" },
                    { 93, "Toilet Cleaner", "शौचालय स्वच्छक" },
                    { 94, "Floor Cleaner", "फरशी स्वच्छक" },
                    { 95, "Mosquito Repellent", "डास प्रतिबंधक" },
                    { 96, "Sanitary Pads", "सॅनिटरी पॅड्स" },
                    { 97, "Diapers", "डायपर" },
                    { 98, "Tissues", "टिश्यू पेपर" },
                    { 99, "Matchbox", "काडेपेटी" },
                    { 100, "Candles", "मेणबत्त्या" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductCatalogItems");
        }
    }
}
