namespace ShopAPI.Models;

internal sealed record ProductCatalogPhotoCredit(
    string Attribution,
    string LicenseUrl,
    string SourceUrl);

internal static class ProductCatalogPhotoCredits
{
    private static readonly IReadOnlyDictionary<int, ProductCatalogPhotoCredit> Credits =
        new Dictionary<int, ProductCatalogPhotoCredit>
        {
      [1] = new("Photo by VinhNguyen.1257 - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Uncooked_ST25_rice_on_bamboo_surface.jpg"),
      [2] = new("Photo by Nga Ahorangi - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Atta_flour.jpg"),
      [3] = new("Photo by Thamizhpparithi Maari - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Maida_flour.jpg"),
      [6] = new("Photo by Sanjay Acharya, aka Sanjay ach at en.wikipedia - CC BY-SA 3.0", "http://creativecommons.org/licenses/by-sa/3.0/", "https://commons.wikimedia.org/wiki/File:Poha.jpg"),
      [7] = new("Photo by Fumikas Sagisavas - CC0", "http://creativecommons.org/publicdomain/zero/1.0/deed.en", "https://commons.wikimedia.org/wiki/File:Dried_sago_pearls.jpg"),
      [10] = new("Photo by Fumikas Sagisavas - CC0", "http://creativecommons.org/publicdomain/zero/1.0/deed.en", "https://commons.wikimedia.org/wiki/File:Corn_flour_(20240709).jpg"),
      [11] = new("Photo by Miansari66 - Public domain", "", "https://commons.wikimedia.org/wiki/File:Tur_Dal.JPG"),
      [12] = new("Photo by Ivar Leidus - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Mung_beans_(Vigna_radiata).jpg"),
      [13] = new("Photo by Rydia~commonswiki - CC BY-SA 2.5", "https://creativecommons.org/licenses/by-sa/2.5", "https://commons.wikimedia.org/wiki/File:Masoor_dal.JPG"),
      [14] = new("Photo by Gaurav Dhwaj Khadka - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Split_Chickpeas.jpg"),
      [15] = new("Photo by தீப்தி செந்தில் - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Urad_dal_black_gram.jpg"),
      [18] = new("Photo by Sanjay Acharya - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Red_Speckled_Kidney_Beans.jpg"),
      [19] = new("Photo by Jorge Royan - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:India_-_Varanasi_green_peas_-_2714.jpg"),
      [20] = new("Photo by OJjnr - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Peanuts_Deshelled_(GROUNDNUTS)_01.jpg"),
      [21] = new("Photo by Lauri Andler (Phantom) - CC BY-SA 3.0", "http://creativecommons.org/licenses/by-sa/3.0/", "https://commons.wikimedia.org/wiki/File:Sugar_2xmacro.jpg"),
      [22] = new("Photo by Ferdous - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Jaggery,_bd.jpg"),
      [23] = new("Photo by Dubravko Sorić SoraZG on Flickr - CC BY 2.0", "https://creativecommons.org/licenses/by/2.0", "https://commons.wikimedia.org/wiki/File:Salt_shaker_on_white_background.jpg"),
      [24] = new("Photo by Evan-Amos - Public domain", "", "https://commons.wikimedia.org/wiki/File:Lipton-mug-tea.jpg"),
      [25] = new("Photo by Julius Schorzman - CC BY-SA 2.0", "https://creativecommons.org/licenses/by-sa/2.0", "https://commons.wikimedia.org/wiki/File:A_small_cup_of_coffee.JPG"),
      [26] = new("Photo by Adam Engelhart - CC BY-SA 2.0", "https://creativecommons.org/licenses/by-sa/2.0", "https://commons.wikimedia.org/wiki/File:Peanut_oil_bottle.jpg"),
      [27] = new("Photo by Gaurav Dhwaj Khadka - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Ghee_2.jpg"),
      [28] = new("Photo by Julikalucky - CC0", "http://creativecommons.org/publicdomain/zero/1.0/deed.en", "https://commons.wikimedia.org/wiki/File:Butter_and_Knive.jpg"),
      [29] = new("Photo by NIAID - CC BY 2.0", "https://creativecommons.org/licenses/by/2.0", "https://commons.wikimedia.org/wiki/File:Glass_of_Milk_(33657535532).jpg"),
      [30] = new("Photo by Sri2161k - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Curd_2.jpg"),
      [31] = new("Photo by Sonja Pauen - Stanhopea - CC BY 2.0 de", "https://creativecommons.org/licenses/by/2.0/de/deed.en", "https://commons.wikimedia.org/wiki/File:Panir_Paneer_Indian_cheese_fresh.jpg"),
      [32] = new("Photo by Original photo by John Sullivan . Edit own work. - Public domain", "", "https://commons.wikimedia.org/wiki/File:Cheese_limburger_edit.jpg"),
      [33] = new("Photo by Ukko-wc - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:Buttermilk-(right)-and-Milk-(left).jpg"),
      [34] = new("Photo by George Chernilevsky - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Eggs_in_basket_2020_G1.jpg"),
      [35] = new("Photo by Tomascastelazo - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Home_made_sour_dough_bread.jpg"),
      [36] = new("Photo by Kellyjeanne9 - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Biscuits_from_Comp%C3%A8re_Lapin.jpg"),
      [37] = new("Photo by TourismSchool - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Rusk_(Dry_Biscuit,twice_baked_bread).jpg"),
      [39] = new("Photo by David Adam Kess - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:(Pasta)_by_David_Adam_Kess_(pic.2).jpg"),
      [40] = new("Photo by Glane23 - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:Fideo_(coiled_vermicelli).JPG"),
      [41] = new("Photo by Ajay Suresh from New York, NY, USA - CC BY 2.0", "https://creativecommons.org/licenses/by/2.0", "https://commons.wikimedia.org/wiki/File:Turmeric_(Haldi)_(49696132012).jpg"),
      [42] = new("Photo by Ajay Suresh from New York, NY, USA - CC BY 2.0", "https://creativecommons.org/licenses/by/2.0", "https://commons.wikimedia.org/wiki/File:Red_Chili_Powder_(Lall_Mirch)_(49695826571).jpg"),
      [43] = new("Photo by Gaurav Dhwaj Khadka - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Coriander_Powder.jpg"),
      [44] = new("Photo by W.alter - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Cumin_seed.jpg"),
      [45] = new("Photo by Rajani Gairshail - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Mustard_seeds_03.jpg"),
      [46] = new("Photo by Sanjay Acharya - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Coriander_Seeds.jpg"),
      [47] = new("Photo by K Hari Krishnan - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:Black_Pepper_(Piper_nigrum)_fruits.jpg"),
      [49] = new("Photo by Jorge Barrios - Public domain", "", "https://commons.wikimedia.org/wiki/File:Cloves.JPG"),
      [50] = new("Photo by formulatehealth - CC BY 2.0", "https://creativecommons.org/licenses/by/2.0", "https://commons.wikimedia.org/wiki/File:Ground_Cinnamon_Powder_and_a_Cinnamon_Stick.jpg"),
      [51] = new("Photo by Gaurav Dhwaj Khadka - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Garam_Masala_1.jpg"),
      [52] = new("Photo by Tricholome - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Asafoetida_resin_(Iran).jpg"),
      [53] = new("Photo by சந்திரகலா - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Fenugreek_Seeds_01.jpg"),
      [55] = new("Photo by Ivar Leidus - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Coconuts_-_single_and_cracked_open.jpg"),
      [56] = new("Photo by Pascal Kings - CC BY 4.0", "https://creativecommons.org/licenses/by/4.0", "https://commons.wikimedia.org/wiki/File:Harvested_vegetables(Onions).jpg"),
      [57] = new("Photo by Rept0n1x - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:Potatoes,_Wirral_flower_and_vegetable_show_-_DSC08219.JPG"),
      [58] = new("Photo by Softeis - CC BY-SA 3.0", "http://creativecommons.org/licenses/by-sa/3.0/", "https://commons.wikimedia.org/wiki/File:Tomato_je.jpg"),
      [59] = new("Photo by Ivar Leidus - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Garlic_bulbs_and_cloves.jpg"),
      [60] = new("Photo by Venkatx5 - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:Ginger_Plant_vs.jpg"),
      [61] = new("Photo by HeraldDesa at English Wikipedia - CC BY-SA 3.0", "https://creativecommons.org/licenses/by-sa/3.0", "https://commons.wikimedia.org/wiki/File:Chili_green.jpg"),
      [62] = new("Photo by André Karwath aka Aka - CC BY-SA 2.5", "https://creativecommons.org/licenses/by-sa/2.5", "https://commons.wikimedia.org/wiki/File:Lemon.jpg"),
      [63] = new("Photo by Rupeshm364 - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Coriander_Leaves.jpg"),
      [64] = new("Photo by Ivar Leidus - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Peanuts_(Arachis_hypogaea)_-_in_shell,_shell_cracked_open,_shelled,_peeled.jpg"),
      [65] = new("Photo by Ranjithkumar Murugesan - CC0", "http://creativecommons.org/publicdomain/zero/1.0/deed.en", "https://commons.wikimedia.org/wiki/File:CASHEW_NUTS.jpg"),
      [66] = new("Photo by Ivar Leidus - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Almonds_-_in_shell,_shell_cracked_open,_shelled,_blanched.jpg"),
      [67] = new("Photo by Paweł Kuźniar ( Jojo_1 , Jojo ) - CC BY-SA 3.0", "http://creativecommons.org/licenses/by-sa/3.0/", "https://commons.wikimedia.org/wiki/File:Raisins_01.jpg"),
      [68] = new("Photo by Ivar Leidus - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Mazafati_dates_-_whole,_halved_and_seed.jpg"),
      [71] = new("Photo by Challinor, Taylor, and Company - CC0", "http://creativecommons.org/publicdomain/zero/1.0/deed.en", "https://commons.wikimedia.org/wiki/File:Pickle_jar_MET_DP227015.jpg"),
      [72] = new("Photo by Navaneeth Krishnan S - CC BY-SA 4.0", "https://creativecommons.org/licenses/by-sa/4.0", "https://commons.wikimedia.org/wiki/File:Papad_(roasted).jpg"),
      [74] = new("Photo by 毒島みるく - CC0", "http://creativecommons.org/publicdomain/zero/1.0/deed.en", "https://commons.wikimedia.org/wiki/File:Fruits_jam_variants.jpg"),
        };

    public static bool TryGet(int id, out ProductCatalogPhotoCredit? credit) =>
        Credits.TryGetValue(id, out credit);
}
