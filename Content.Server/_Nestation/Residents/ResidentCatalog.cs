// Nestation New City CC BY-NC 3.0
namespace Content.Server._Nestation.Residents;

public static class ResidentCatalog
{
    public static readonly (string Key, string Category)[] ItemKeywords =
    {
        ("cigpack", "cigpack"),
        ("cigarettepack", "cigpack"),
        ("cigcase", "cigpack"),
        ("cigarette", "cigarette"),
        ("cigar", "cigarette"),
        ("lighter", "lighter"),
        ("matchbox", "lighter"),
        ("matchstick", "lighter"),
        ("pillcanister", "medkit"),
        ("pill", "pill"),
        ("medkit", "medkit"),
        ("firstaid", "medkit"),
        ("gauze", "gauze"),
        ("bandage", "gauze"),
        ("brutepack", "brutepack"),
        ("bruisepack", "brutepack"),
        ("ointment", "ointment"),
        ("burnmesh", "ointment"),
        ("regenerativemesh", "ointment"),
        ("flashlight", "flashlight"),
        ("lantern", "flashlight"),
        ("seclite", "flashlight"),
        ("toolbox", "toolbox"),
        ("crowbar", "crowbar"),
        ("wrench", "wrench"),
        ("screwdriver", "screwdriver"),
        ("welder", "welder"),
        ("multitool", "multitool"),
        ("gloves", "gloves"),
        ("beret", "hat"),
        ("helmet", "hat"),
        ("hat", "hat"),
        ("cap", "hat"),
        ("mask", "mask"),
        ("shoes", "shoes"),
        ("boots", "shoes"),
        ("sneakers", "shoes"),
        ("spacesuit", "suit"),
        ("hardsuit", "suit"),
        ("armor", "suit"),
        ("backpack", "bag"),
        ("duffel", "bag"),
        ("satchel", "bag"),
        ("idcard", "idcard"),
        ("pda", "pda"),
        ("cash", "cash"),
        ("credit", "cash"),
        ("book", "book"),
        ("paper", "paper"),
        ("pen", "paper"),
        ("crayon", "paper"),
        ("plush", "toy"),
        ("toy", "toy"),
        ("figure", "toy"),
        ("balloon", "toy"),
        ("bikehorn", "clown"),
        ("banana", "clown"),
        ("bucket", "janitor"),
        ("mop", "janitor"),
        ("soap", "janitor"),
        ("trashbag", "janitor"),
        ("extinguisher", "extinguisher"),
        ("oxygentank", "tank"),
        ("emergencytank", "tank"),
        ("grenade", "grenade"),
        ("explosive", "grenade"),
        ("pistol", "gun"),
        ("revolver", "gun"),
        ("rifle", "gun"),
        ("shotgun", "gun"),
        ("smg", "gun"),
        ("taser", "gun"),
        ("disabler", "gun"),
        ("laser", "gun"),
        ("knife", "melee"),
        ("dagger", "melee"),
        ("sword", "melee"),
        ("katana", "melee"),
        ("machete", "melee"),
        ("baton", "melee"),
        ("spear", "melee"),
        ("pickaxe", "melee"),
        ("fireaxe", "melee"),
        ("battery", "battery"),
        ("powercell", "battery"),
        ("bat", "melee"),
        ("cablecoil", "cable"),
        ("beaker", "container"),
        ("vial", "container"),
        ("cards", "cards"),
        ("dice", "cards"),
        ("guitar", "instrument"),
        ("violin", "instrument"),
        ("saxophone", "instrument"),
        ("trumpet", "instrument"),
        ("harmonica", "instrument"),
        ("accordion", "instrument"),
        ("camera", "camera"),
        ("headset", "radio"),
        ("radio", "radio"),
    };

    public static readonly string[] AlcoholKeywords =
    {
        "beer", "drinkale", "whiskey", "whisky", "vodka", "wine", "drinkrum", "drinkgin", "tequila", "cognac", "absinthe",
        "champagne", "vermouth", "liquor", "kahlua", "sake", "mead", "brandy", "moonshine", "cocktail", "bourbon",
        "patron", "goldschlager", "cremewhite", "hooch",
    };

    public static readonly HashSet<string> CuriousTakeables = new()
    {
        "flashlight", "crowbar", "wrench", "screwdriver", "gloves", "hat", "cash", "book", "paper", "toy",
        "clown", "camera", "radio", "cards", "instrument", "battery", "janitor", "extinguisher",
    };

    public static readonly HashSet<string> HealingCategories = new()
    {
        "pill", "gauze", "brutepack", "ointment",
    };

    public static readonly (string Key, string Id)[] HostileKeywords =
    {
        ("xeno", "hostile-xeno"),
        ("spider", "hostile-spider"),
        ("carp", "hostile-carp"),
        ("dragon", "hostile-dragon"),
        ("zombie", "hostile-zombie"),
        ("blob", "hostile-blob"),
        ("bear", "hostile-bear"),
        ("cobra", "hostile-cobra"),
        ("snake", "hostile-snake"),
        ("slime", "hostile-slime"),
        ("revenant", "hostile-revenant"),
        ("mimic", "hostile-mimic"),
        ("ratking", "hostile-ratking"),
        ("syndicate", "hostile-syndicate"),
        ("nukeop", "hostile-syndicate"),
    };

    public static readonly (string Key, string Id)[] AnimalKeywords =
    {
        ("mobcat", "animal-cat"),
        ("mobdog", "animal-dog"),
        ("mobcorgi", "animal-corgi"),
        ("mobmouse", "animal-mouse"),
        ("mobmonkey", "animal-monkey"),
        ("mobchicken", "animal-chicken"),
        ("mobcow", "animal-cow"),
        ("mobgoat", "animal-goat"),
        ("mobpig", "animal-pig"),
        ("mobfox", "animal-fox"),
        ("moblizard", "animal-lizard"),
        ("mobbat", "animal-bat"),
        ("mobparrot", "animal-parrot"),
        ("mobduck", "animal-duck"),
        ("mobcrab", "animal-crab"),
        ("mobfrog", "animal-frog"),
    };

    public static readonly Dictionary<string, string> Species = new()
    {
        { "Human", "species-human" },
        { "Reptilian", "species-reptilian" },
        { "Vox", "species-vox" },
        { "Moth", "species-moth" },
        { "Diona", "species-diona" },
        { "SlimePerson", "species-slimeperson" },
        { "Dwarf", "species-dwarf" },
        { "Vulpkanin", "species-vulpkanin" },
        { "Tajaran", "species-tajaran" },
        { "Arachnid", "species-arachnid" },
        { "Skeleton", "species-skeleton" },
        { "IPC", "species-ipc" },
    };

    public static readonly Dictionary<string, string> Jobs = new()
    {
        { "Captain", "job-captain" },
        { "HeadOfPersonnel", "job-hop" },
        { "HeadOfSecurity", "job-hos" },
        { "Warden", "job-warden" },
        { "SecurityOfficer", "job-officer" },
        { "SecurityCadet", "job-officer" },
        { "Detective", "job-detective" },
        { "ChiefMedicalOfficer", "job-cmo" },
        { "MedicalDoctor", "job-doctor" },
        { "MedicalIntern", "job-doctor" },
        { "Chemist", "job-chemist" },
        { "Paramedic", "job-paramedic" },
        { "Psychologist", "job-psychologist" },
        { "ResearchDirector", "job-rd" },
        { "Scientist", "job-scientist" },
        { "ResearchAssistant", "job-scientist" },
        { "ChiefEngineer", "job-ce" },
        { "StationEngineer", "job-engineer" },
        { "TechnicalAssistant", "job-engineer" },
        { "AtmosphericTechnician", "job-atmos" },
        { "Quartermaster", "job-qm" },
        { "CargoTechnician", "job-cargo" },
        { "SalvageSpecialist", "job-salvage" },
        { "Janitor", "job-janitor" },
        { "Bartender", "job-bartender" },
        { "Chef", "job-chef" },
        { "Botanist", "job-botanist" },
        { "Clown", "job-clown" },
        { "Mime", "job-mime" },
        { "Musician", "job-musician" },
        { "Librarian", "job-librarian" },
        { "Chaplain", "job-chaplain" },
        { "Lawyer", "job-lawyer" },
        { "Passenger", "job-passenger" },
        { "ServiceWorker", "job-passenger" },
        { "Reporter", "job-reporter" },
    };

    public static readonly (string[] Words, string Id)[] Intents =
    {
        (new[] { "убью", "прикончу", "сдохни", "зарежу", "пристрелю", "урою", "порву", "сдохнешь" }, "hear-threat"),
        (new[] { "дурак", "идиот", "тупой", "урод", "мразь", "сволочь", "придурок", "дебил", "тупица", "лох" }, "hear-insult"),
        (new[] { "врач", "доктор", "медик", "хилл", "лечи", "ранен", "умираю" }, "hear-medic"),
        (new[] { "охрана", "сб ", "полиция", "стража", "арестуйте", "вор" }, "hear-security"),
        (new[] { "пожар", "горим", "горит", "огонь" }, "hear-fire"),
        (new[] { "на помощь", "помоги", "помогите", "спаси", "помощь" }, "hear-help"),
        (new[] { "ксено", "тревога", "бегите", "опасно", "монстр", "чужие", "твари", "тварь", "атака", "предатель", "синдикат", "нюки", "зомби", "кровь", "убийца" }, "hear-warning"),
        (new[] { "как тебя зовут", "твое имя", "кто ты", "представься", "как звать" }, "hear-name"),
        (new[] { "где бар", "как пройти в бар", "где выпить" }, "hear-where-bar"),
        (new[] { "где мед", "где медбей", "где врач", "где лечат" }, "hear-where-med"),
        (new[] { "где ", "как пройти", "куда ", "дорога" }, "hear-where"),
        (new[] { "сигарет", "закурить", "прикурить", "курить", "сигаретку" }, "hear-cigarette"),
        (new[] { "выпить", "выпьем", "налей", "бухло", "пива", "пиво", "водки", "алкоголь" }, "hear-drink"),
        (new[] { "деньги", "денег", "монет", "кредит", "заплачу", "займи" }, "hear-money"),
        (new[] { "еда", "еды", "голоден", "голодн", "хлеб", "пожрать", "поесть" }, "hear-food"),
        (new[] { "работа", "работать", "профессия", "должность" }, "hear-job"),
        (new[] { "смена", "смену", "шифт", "раунд" }, "hear-shift"),
        (new[] { "купить", "продам", "куплю", "цена", "сколько стоит", "обмен", "торг" }, "hear-trade"),
        (new[] { "как дела", "как жизнь", "как ты", "как сам", "как оно" }, "hear-how-are-you"),
        (new[] { "что делаешь", "чем занят", "чем занимаешься" }, "hear-what-doing"),
        (new[] { "что нового", "слышал", "новости", "слухи" }, "hear-rumor"),
        (new[] { "стой", "замри", "не двигайся", "руки вверх" }, "hear-order-stop"),
        (new[] { "иди за мной", "за мной", "следуй", "пошли", "идем" }, "hear-order-follow"),
        (new[] { "привет", "здравств", "здаров", "добрый", "доброе", "добрая", "салют", "приветствую", "хай", "хэй" }, "hear-greet"),
        (new[] { "пока", "до свидан", "удачи", "прощай", "бывай" }, "hear-farewell"),
        (new[] { "спасибо", "благодарю", "спс" }, "hear-thanks"),
        (new[] { "прости", "извини", "простите", "извините", "сорян" }, "hear-sorry"),
        (new[] { "молодец", "красавчик", "отлично", "здорово", "круто", "классно" }, "hear-compliment"),
        (new[] { "хаха", "ахах", "лол", "смешно", "ржу", "шутка", "анекдот" }, "hear-joke"),
    };

    public static readonly Dictionary<string, string> Memory = new()
    {
        { "hurt-heavy", "Меня сильно ранили в районе: {area}" },
        { "hurt-critical", "Я был на грани смерти в районе: {area}" },
        { "on-fire", "Я загорелся в районе: {area}" },
        { "starving", "Чуть не умер с голоду в районе: {area}" },
        { "parched", "Чуть не умер от жажды в районе: {area}" },
        { "fed", "Поел в районе: {area}" },
        { "quenched", "Напился в районе: {area}" },
        { "no-food", "Не нашел еды в районе: {area}" },
        { "weapon-grab", "Подобрал оружие в районе: {area}" },
        { "locker-found", "Нашел кое-что в шкафу в районе: {area}" },
        { "heal-done", "Подлечился в районе: {area}" },
        { "saw-corpse", "Нашел тело в районе: {area}" },
        { "saw-crit", "Видел умирающего в районе: {area}" },
        { "saw-burning", "Видел горящего человека в районе: {area}" },
        { "saw-armed-gun", "Видел вооруженного человека ({target}) в районе: {area}" },
        { "saw-friend", "Встретил друга {target} в районе: {area}" },
        { "saw-enemy", "Столкнулся с недругом {target} в районе: {area}" },
        { "saw-armed-threat", "Видел человека с оружием наготове ({target}) в районе: {area}" },
        { "saw-fight", "Видел драку в районе: {area}" },
        { "saw-kill", "Видел убийство в районе: {area}" },
        { "friend-attacked", "Видел, как избивали друга {target} в районе: {area}" },
        { "friend-killed", "Видел, как убили друга {target} в районе: {area}" },
        { "gunshot", "Слышал стрельбу в районе: {area}" },
        { "bang", "Слышал сильный грохот в районе: {area}" },
        { "attacked-person", "Меня ударил {target} в районе: {area}" },
        { "attacked-hostile", "На меня напало существо в районе: {area}" },
        { "pulled", "Меня потащил {target} в районе: {area}" },
        { "robbed", "Меня обокрал {target} в районе: {area}" },
        { "hear-greet", "{target} поздоровался со мной в районе: {area}" },
        { "hear-threat", "{target} угрожал мне в районе: {area}" },
        { "hear-insult", "{target} оскорбил меня в районе: {area}" },
        { "hear-compliment", "{target} похвалил меня в районе: {area}" },
    };

    public static readonly string[] Areas =
    {
        "hallway", "bar", "kitchen", "botany", "cargo", "salvage", "engineering", "atmos", "medbay", "science",
        "security", "bridge", "dorms", "library", "chapel", "janitor", "theatre", "gym", "arrivals", "maintenance",
    };

    public static readonly string[] AlertIds = { "green", "blue", "violet", "yellow", "red", "gamma", "delta", "epsilon" };

    public static string Classify(string prototypeId)
    {
        var id = prototypeId.ToLowerInvariant();
        foreach (var (key, category) in ItemKeywords)
        {
            if (id.Contains(key))
                return category;
        }

        return string.Empty;
    }

    public static bool IsAlcohol(string prototypeId)
    {
        var id = prototypeId.ToLowerInvariant();
        if (id.Contains("soda") || id.Contains("juice") || id.Contains("cola") || id.Contains("water") || id.Contains("milk") || id.Contains("coffee") || id.Contains("tea"))
            return false;

        foreach (var key in AlcoholKeywords)
        {
            if (id.Contains(key))
                return true;
        }

        return false;
    }
}
