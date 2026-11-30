namespace UserManagement.Web.Models;

/// <summary>Fixed dropdown values for the address form. Used for rendering and for server-side validation.</summary>
public static class AddressOptions
{
    public static readonly IReadOnlyList<string> Countries = ["India", "Russia"];

    /// <summary>The 28 Indian states followed by the 8 union territories.</summary>
    public static readonly IReadOnlyList<string> IndianStates =
    [
        "Andhra Pradesh", "Arunachal Pradesh", "Assam", "Bihar", "Chhattisgarh", "Goa", "Gujarat", "Haryana",
        "Himachal Pradesh", "Jharkhand", "Karnataka", "Kerala", "Madhya Pradesh", "Maharashtra", "Manipur",
        "Meghalaya", "Mizoram", "Nagaland", "Odisha", "Punjab", "Rajasthan", "Sikkim", "Tamil Nadu", "Telangana",
        "Tripura", "Uttar Pradesh", "Uttarakhand", "West Bengal",
        "Andaman and Nicobar Islands", "Chandigarh", "Dadra and Nagar Haveli and Daman and Diu", "Delhi",
        "Jammu and Kashmir", "Ladakh", "Lakshadweep", "Puducherry"
    ];

    /// <summary>Russian federal subjects (republics, krais, oblasts, okrugs and the federal cities).</summary>
    public static readonly IReadOnlyList<string> RussianRegions =
    [
        "Adygea", "Altai Republic", "Altai Krai", "Amur Oblast", "Arkhangelsk Oblast",
        "Astrakhan Oblast", "Bashkortostan", "Belgorod Oblast", "Bryansk Oblast", "Buryatia",
        "Chechnya", "Chelyabinsk Oblast", "Chukotka", "Chuvashia", "Crimea",
        "Dagestan", "Ingushetia", "Irkutsk Oblast", "Ivanovo Oblast", "Jewish Autonomous Oblast",
        "Kabardino-Balkaria", "Kaliningrad Oblast", "Kalmykia", "Kaluga Oblast", "Kamchatka Krai",
        "Karachay-Cherkessia", "Karelia", "Kemerovo Oblast", "Khabarovsk Krai", "Khakassia",
        "Khanty-Mansi Autonomous Okrug", "Kirov Oblast", "Komi Republic", "Kostroma Oblast", "Krasnodar Krai",
        "Krasnoyarsk Krai", "Kurgan Oblast", "Kursk Oblast", "Leningrad Oblast", "Lipetsk Oblast",
        "Magadan Oblast", "Mari El", "Mordovia", "Moscow", "Moscow Oblast",
        "Murmansk Oblast", "Nenets Autonomous Okrug", "Nizhny Novgorod Oblast", "North Ossetia-Alania", "Novgorod Oblast",
        "Novosibirsk Oblast", "Omsk Oblast", "Orenburg Oblast", "Oryol Oblast", "Penza Oblast",
        "Perm Krai", "Primorsky Krai", "Pskov Oblast", "Rostov Oblast", "Ryazan Oblast",
        "Saint Petersburg", "Sakha (Yakutia)", "Sakhalin Oblast", "Samara Oblast", "Saratov Oblast",
        "Sevastopol", "Smolensk Oblast", "Stavropol Krai", "Sverdlovsk Oblast", "Tambov Oblast",
        "Tatarstan", "Tomsk Oblast", "Tula Oblast", "Tuva", "Tver Oblast",
        "Tyumen Oblast", "Udmurtia", "Ulyanovsk Oblast", "Vladimir Oblast", "Volgograd Oblast",
        "Vologda Oblast", "Voronezh Oblast", "Yamalo-Nenets Autonomous Okrug", "Yaroslavl Oblast", "Zabaykalsky Krai"
    ];

    /// <summary>The states/regions valid for a country; empty when the country is not one of <see cref="Countries"/>.</summary>
    public static IReadOnlyList<string> StatesFor(string? country) => country switch
    {
        "India" => IndianStates,
        "Russia" => RussianRegions,
        _ => []
    };
}
