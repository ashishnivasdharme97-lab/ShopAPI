using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddProductCatalogImagesAndMoreProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImagePath",
                table: "ProductCatalogItems",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 1,
                column: "ImagePath",
                value: "catalog/0001.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 2,
                column: "ImagePath",
                value: "catalog/0002.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 3,
                column: "ImagePath",
                value: "catalog/0003.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 4,
                column: "ImagePath",
                value: "catalog/0004.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 5,
                column: "ImagePath",
                value: "catalog/0005.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 6,
                column: "ImagePath",
                value: "catalog/0006.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 7,
                column: "ImagePath",
                value: "catalog/0007.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 8,
                column: "ImagePath",
                value: "catalog/0008.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 9,
                column: "ImagePath",
                value: "catalog/0009.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 10,
                column: "ImagePath",
                value: "catalog/0010.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 11,
                column: "ImagePath",
                value: "catalog/0011.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 12,
                column: "ImagePath",
                value: "catalog/0012.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 13,
                column: "ImagePath",
                value: "catalog/0013.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 14,
                column: "ImagePath",
                value: "catalog/0014.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 15,
                column: "ImagePath",
                value: "catalog/0015.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 16,
                column: "ImagePath",
                value: "catalog/0016.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 17,
                column: "ImagePath",
                value: "catalog/0017.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 18,
                column: "ImagePath",
                value: "catalog/0018.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 19,
                column: "ImagePath",
                value: "catalog/0019.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 20,
                column: "ImagePath",
                value: "catalog/0020.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 21,
                column: "ImagePath",
                value: "catalog/0021.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 22,
                column: "ImagePath",
                value: "catalog/0022.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 23,
                column: "ImagePath",
                value: "catalog/0023.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 24,
                column: "ImagePath",
                value: "catalog/0024.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 25,
                column: "ImagePath",
                value: "catalog/0025.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 26,
                column: "ImagePath",
                value: "catalog/0026.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 27,
                column: "ImagePath",
                value: "catalog/0027.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 28,
                column: "ImagePath",
                value: "catalog/0028.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 29,
                column: "ImagePath",
                value: "catalog/0029.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 30,
                column: "ImagePath",
                value: "catalog/0030.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 31,
                column: "ImagePath",
                value: "catalog/0031.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 32,
                column: "ImagePath",
                value: "catalog/0032.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 33,
                column: "ImagePath",
                value: "catalog/0033.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 34,
                column: "ImagePath",
                value: "catalog/0034.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 35,
                column: "ImagePath",
                value: "catalog/0035.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 36,
                column: "ImagePath",
                value: "catalog/0036.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 37,
                column: "ImagePath",
                value: "catalog/0037.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 38,
                column: "ImagePath",
                value: "catalog/0038.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 39,
                column: "ImagePath",
                value: "catalog/0039.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 40,
                column: "ImagePath",
                value: "catalog/0040.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 41,
                column: "ImagePath",
                value: "catalog/0041.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 42,
                column: "ImagePath",
                value: "catalog/0042.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 43,
                column: "ImagePath",
                value: "catalog/0043.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 44,
                column: "ImagePath",
                value: "catalog/0044.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 45,
                column: "ImagePath",
                value: "catalog/0045.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 46,
                column: "ImagePath",
                value: "catalog/0046.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 47,
                column: "ImagePath",
                value: "catalog/0047.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 48,
                column: "ImagePath",
                value: "catalog/0048.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 49,
                column: "ImagePath",
                value: "catalog/0049.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 50,
                column: "ImagePath",
                value: "catalog/0050.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 51,
                column: "ImagePath",
                value: "catalog/0051.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 52,
                column: "ImagePath",
                value: "catalog/0052.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 53,
                column: "ImagePath",
                value: "catalog/0053.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 54,
                column: "ImagePath",
                value: "catalog/0054.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 55,
                column: "ImagePath",
                value: "catalog/0055.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 56,
                column: "ImagePath",
                value: "catalog/0056.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 57,
                column: "ImagePath",
                value: "catalog/0057.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 58,
                column: "ImagePath",
                value: "catalog/0058.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 59,
                column: "ImagePath",
                value: "catalog/0059.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 60,
                column: "ImagePath",
                value: "catalog/0060.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 61,
                column: "ImagePath",
                value: "catalog/0061.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 62,
                column: "ImagePath",
                value: "catalog/0062.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 63,
                column: "ImagePath",
                value: "catalog/0063.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 64,
                column: "ImagePath",
                value: "catalog/0064.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 65,
                column: "ImagePath",
                value: "catalog/0065.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 66,
                column: "ImagePath",
                value: "catalog/0066.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 67,
                column: "ImagePath",
                value: "catalog/0067.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 68,
                column: "ImagePath",
                value: "catalog/0068.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 69,
                column: "ImagePath",
                value: "catalog/0069.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 70,
                column: "ImagePath",
                value: "catalog/0070.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 71,
                column: "ImagePath",
                value: "catalog/0071.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 72,
                column: "ImagePath",
                value: "catalog/0072.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 73,
                column: "ImagePath",
                value: "catalog/0073.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 74,
                column: "ImagePath",
                value: "catalog/0074.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 75,
                column: "ImagePath",
                value: "catalog/0075.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 76,
                column: "ImagePath",
                value: "catalog/0076.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 77,
                column: "ImagePath",
                value: "catalog/0077.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 78,
                column: "ImagePath",
                value: "catalog/0078.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 79,
                column: "ImagePath",
                value: "catalog/0079.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 80,
                column: "ImagePath",
                value: "catalog/0080.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 81,
                column: "ImagePath",
                value: "catalog/0081.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 82,
                column: "ImagePath",
                value: "catalog/0082.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 83,
                column: "ImagePath",
                value: "catalog/0083.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 84,
                column: "ImagePath",
                value: "catalog/0084.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 85,
                column: "ImagePath",
                value: "catalog/0085.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 86,
                column: "ImagePath",
                value: "catalog/0086.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 87,
                column: "ImagePath",
                value: "catalog/0087.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 88,
                column: "ImagePath",
                value: "catalog/0088.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 89,
                column: "ImagePath",
                value: "catalog/0089.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 90,
                column: "ImagePath",
                value: "catalog/0090.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 91,
                column: "ImagePath",
                value: "catalog/0091.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 92,
                column: "ImagePath",
                value: "catalog/0092.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 93,
                column: "ImagePath",
                value: "catalog/0093.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 94,
                column: "ImagePath",
                value: "catalog/0094.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 95,
                column: "ImagePath",
                value: "catalog/0095.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 96,
                column: "ImagePath",
                value: "catalog/0096.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 97,
                column: "ImagePath",
                value: "catalog/0097.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 98,
                column: "ImagePath",
                value: "catalog/0098.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 99,
                column: "ImagePath",
                value: "catalog/0099.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 100,
                column: "ImagePath",
                value: "catalog/0100.svg");

            migrationBuilder.InsertData(
                table: "ProductCatalogItems",
                columns: new[] { "Id", "EnglishName", "ImagePath", "MarathiName" },
                values: new object[,]
                {
                    { 101, "Apple", "catalog/0101.svg", "सफरचंद" },
                    { 102, "Banana", "catalog/0102.svg", "केळी" },
                    { 103, "Orange", "catalog/0103.svg", "संत्रे" },
                    { 104, "Mango", "catalog/0104.svg", "आंबा" },
                    { 105, "Grapes", "catalog/0105.svg", "द्राक्षे" },
                    { 106, "Pomegranate", "catalog/0106.svg", "डाळिंब" },
                    { 107, "Guava", "catalog/0107.svg", "पेरू" },
                    { 108, "Papaya", "catalog/0108.svg", "पपई" },
                    { 109, "Watermelon", "catalog/0109.svg", "कलिंगड" },
                    { 110, "Pineapple", "catalog/0110.svg", "अननस" },
                    { 111, "Sweet Lime", "catalog/0111.svg", "मोसंबी" },
                    { 112, "Cucumber", "catalog/0112.svg", "काकडी" },
                    { 113, "Carrot", "catalog/0113.svg", "गाजर" },
                    { 114, "Beetroot", "catalog/0114.svg", "बीट" },
                    { 115, "Cabbage", "catalog/0115.svg", "कोबी" },
                    { 116, "Cauliflower", "catalog/0116.svg", "फुलकोबी" },
                    { 117, "Brinjal", "catalog/0117.svg", "वांगी" },
                    { 118, "Okra", "catalog/0118.svg", "भेंडी" },
                    { 119, "Spinach", "catalog/0119.svg", "पालक" },
                    { 120, "Fenugreek Leaves", "catalog/0120.svg", "मेथी" },
                    { 121, "Bottle Gourd", "catalog/0121.svg", "दुधी भोपळा" },
                    { 122, "Pumpkin", "catalog/0122.svg", "भोपळा" },
                    { 123, "Green Beans", "catalog/0123.svg", "फरसबी" },
                    { 124, "Capsicum", "catalog/0124.svg", "ढोबळी मिरची" },
                    { 125, "Radish", "catalog/0125.svg", "मुळा" },
                    { 126, "Sweet Potato", "catalog/0126.svg", "रताळे" },
                    { 127, "Drumstick", "catalog/0127.svg", "शेवगा" },
                    { 128, "Curry Leaves", "catalog/0128.svg", "कढीपत्ता" },
                    { 129, "Mint Leaves", "catalog/0129.svg", "पुदिना" },
                    { 130, "Green Gram", "catalog/0130.svg", "मूग" },
                    { 131, "Pigeon Peas", "catalog/0131.svg", "तूर" },
                    { 132, "Black Gram", "catalog/0132.svg", "उडीद" },
                    { 133, "Horse Gram", "catalog/0133.svg", "कुळीथ" },
                    { 134, "Soybeans", "catalog/0134.svg", "सोयाबीन" },
                    { 135, "White Peas", "catalog/0135.svg", "पांढरे वाटाणे" },
                    { 136, "Puffed Rice", "catalog/0136.svg", "मुरमुरे" },
                    { 137, "Roasted Gram", "catalog/0137.svg", "फुटाणे" },
                    { 138, "Desiccated Coconut", "catalog/0138.svg", "सुके खोबरे किस" },
                    { 139, "Flax Seeds", "catalog/0139.svg", "जवस" },
                    { 140, "Sesame Seeds", "catalog/0140.svg", "तीळ" },
                    { 141, "Fennel Seeds", "catalog/0141.svg", "बडीशेप" },
                    { 142, "Carom Seeds", "catalog/0142.svg", "ओवा" },
                    { 143, "Poppy Seeds", "catalog/0143.svg", "खसखस" },
                    { 144, "Dry Red Chili", "catalog/0144.svg", "सुकी लाल मिरची" },
                    { 145, "Bay Leaf", "catalog/0145.svg", "तमालपत्र" },
                    { 146, "Nutmeg", "catalog/0146.svg", "जायफळ" },
                    { 147, "Mace", "catalog/0147.svg", "जावित्री" },
                    { 148, "Rock Salt", "catalog/0148.svg", "सैंधव मीठ" },
                    { 149, "Black Salt", "catalog/0149.svg", "काळे मीठ" },
                    { 150, "Iodized Salt", "catalog/0150.svg", "आयोडीनयुक्त मीठ" },
                    { 151, "Baking Soda", "catalog/0151.svg", "खाण्याचा सोडा" },
                    { 152, "Baking Powder", "catalog/0152.svg", "बेकिंग पावडर" },
                    { 153, "Yeast", "catalog/0153.svg", "यीस्ट" },
                    { 154, "Custard Powder", "catalog/0154.svg", "कस्टर्ड पावडर" },
                    { 155, "Cocoa Powder", "catalog/0155.svg", "कोको पावडर" },
                    { 156, "Corn Flour", "catalog/0156.svg", "कॉर्नफ्लोअर" },
                    { 157, "Oats", "catalog/0157.svg", "ओट्स" },
                    { 158, "Cornflakes", "catalog/0158.svg", "कॉर्नफ्लेक्स" },
                    { 159, "Muesli", "catalog/0159.svg", "म्यूसली" },
                    { 160, "Pav", "catalog/0160.svg", "पाव" },
                    { 161, "Bun", "catalog/0161.svg", "बन" },
                    { 162, "Khari Biscuits", "catalog/0162.svg", "खारी बिस्किटे" },
                    { 163, "Cream Biscuits", "catalog/0163.svg", "क्रीम बिस्किटे" },
                    { 164, "Wafer Biscuits", "catalog/0164.svg", "वेफर्स बिस्किटे" },
                    { 165, "Papdi", "catalog/0165.svg", "पापडी" },
                    { 166, "Sev", "catalog/0166.svg", "शेव" },
                    { 167, "Chivda", "catalog/0167.svg", "चिवडा" },
                    { 168, "Chakli", "catalog/0168.svg", "चकली" },
                    { 169, "Bhujia", "catalog/0169.svg", "भुजिया" },
                    { 170, "Popcorn", "catalog/0170.svg", "पॉपकॉर्न" },
                    { 171, "Lollipop", "catalog/0171.svg", "लॉलीपॉप" },
                    { 172, "Chewing Gum", "catalog/0172.svg", "च्युइंग गम" },
                    { 173, "Tooth Powder", "catalog/0173.svg", "दंतमंजन" },
                    { 174, "Hair Oil", "catalog/0174.svg", "केसांचे तेल" },
                    { 175, "Conditioner", "catalog/0175.svg", "कंडिशनर" },
                    { 176, "Face Wash", "catalog/0176.svg", "फेस वॉश" },
                    { 177, "Moisturizing Cream", "catalog/0177.svg", "मॉइश्चरायझिंग क्रीम" },
                    { 178, "Talcum Powder", "catalog/0178.svg", "टाल्कम पावडर" },
                    { 179, "Shaving Cream", "catalog/0179.svg", "दाढी करण्याची क्रीम" },
                    { 180, "Razor", "catalog/0180.svg", "रेझर" },
                    { 181, "Hand Wash", "catalog/0181.svg", "हँड वॉश" },
                    { 182, "Hand Sanitizer", "catalog/0182.svg", "हँड सॅनिटायझर" },
                    { 183, "Disinfectant Liquid", "catalog/0183.svg", "जंतुनाशक द्रव" },
                    { 184, "Glass Cleaner", "catalog/0184.svg", "काच स्वच्छक" },
                    { 185, "Scrub Pad", "catalog/0185.svg", "घासणी पॅड" },
                    { 186, "Garbage Bags", "catalog/0186.svg", "कचऱ्याच्या पिशव्या" },
                    { 187, "Aluminum Foil", "catalog/0187.svg", "ॲल्युमिनियम फॉइल" },
                    { 188, "Cling Film", "catalog/0188.svg", "क्लिंग फिल्म" },
                    { 189, "Paper Cups", "catalog/0189.svg", "कागदी कप" },
                    { 190, "Paper Plates", "catalog/0190.svg", "कागदी ताटे" },
                    { 191, "LED Bulb", "catalog/0191.svg", "एलईडी बल्ब" },
                    { 192, "Electric Battery", "catalog/0192.svg", "इलेक्ट्रिक बॅटरी" },
                    { 193, "Mosquito Coil", "catalog/0193.svg", "मच्छर अगरबत्ती" },
                    { 194, "Mosquito Spray", "catalog/0194.svg", "डास मारण्याचा स्प्रे" },
                    { 195, "Incense Sticks", "catalog/0195.svg", "अगरबत्ती" },
                    { 196, "Camphor", "catalog/0196.svg", "कापूर" },
                    { 197, "Cotton Wicks", "catalog/0197.svg", "कापसाच्या वाती" },
                    { 198, "Safety Pins", "catalog/0198.svg", "सेफ्टी पिन" },
                    { 199, "Adhesive Tape", "catalog/0199.svg", "चिकट टेप" },
                    { 200, "Notebook", "catalog/0200.svg", "वही" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductCatalogItems_ImagePath_NotEmpty",
                table: "ProductCatalogItems",
                sql: "\"ImagePath\" <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductCatalogItems_ImagePath_NotEmpty",
                table: "ProductCatalogItems");

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 101);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 102);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 103);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 104);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 105);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 106);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 107);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 108);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 109);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 110);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 111);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 112);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 113);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 114);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 115);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 116);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 117);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 118);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 119);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 120);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 121);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 122);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 123);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 124);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 125);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 126);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 127);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 128);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 129);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 130);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 131);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 132);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 133);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 134);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 135);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 136);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 137);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 138);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 139);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 140);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 141);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 142);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 143);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 144);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 145);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 146);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 147);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 148);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 149);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 150);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 151);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 152);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 153);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 154);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 155);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 156);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 157);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 158);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 159);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 160);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 161);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 162);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 163);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 164);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 165);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 166);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 167);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 168);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 169);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 170);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 171);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 172);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 173);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 174);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 175);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 176);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 177);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 178);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 179);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 180);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 181);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 182);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 183);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 184);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 185);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 186);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 187);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 188);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 189);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 190);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 191);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 192);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 193);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 194);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 195);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 196);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 197);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 198);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 199);

            migrationBuilder.DeleteData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 200);

            migrationBuilder.DropColumn(
                name: "ImagePath",
                table: "ProductCatalogItems");
        }
    }
}
