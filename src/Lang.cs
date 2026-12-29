using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

// Texts are written in Uzbek in the code; this file holds the English ones. The setup uses it too.
static class L
{
    public static bool English;
    public static readonly HashSet<string> Missed = new HashSet<string>(); // texts without a translation, for the tests

    // 0 like Windows, 1 Uzbek, 2 English
    public static void Use(int lang) { English = lang == 2 || lang != 1 && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "uz"; }
    // Whoever used the program before it had a second language keeps Uzbek.
    public static int Saved(string dir)
    {
        try
        {
            string app = Path.Combine(dir, "app.ini"); int n;
            string line = File.Exists(app) ? File.ReadAllLines(app).FirstOrDefault(l => l.StartsWith("Language=")) : null;
            if (line != null) return int.TryParse(line.Substring(9), out n) ? n : 0;
            return File.Exists(Path.Combine(dir, "settings.ini")) ? 1 : 0;
        }
        catch (Exception) { return 0; } // unreadable: like Windows
    }
    public static string T(string uz)
    {
        string en; if (!English || uz.Length < 2) return uz;
        if (Words.TryGetValue(uz, out en)) return en;
        if (!Words.ContainsValue(uz)) Missed.Add(uz);
        return uz;
    }
    public static string F(string uz, params object[] a) { return string.Format(CultureInfo.InvariantCulture, T(uz), a); }

    static readonly Dictionary<string, string> Words = Make(new[] {
        // rows
        "FPS", "FPS", "GPU", "GPU", "CPU", "CPU", "RAM", "RAM", "VRAM", "VRAM", "SSD", "SSD", "1%", "1%", "0.1%", "0.1%", "GPU Hz", "GPU Hz", "CPU Hz", "CPU Hz", "RAM Hz", "RAM Hz", "VRAM Hz", "VRAM Hz",
        "GPU W", "GPU W", "CPU W", "CPU W", "Bat W", "Bat W", "~W", "~W", "FAN", "FAN", "Hot", "Hot", "Limit", "Limit", "CPU fan", "CPU fan", "Disk", "Disk", "Ping", "Ping", "Wi-Fi", "Wi-Fi", "Monitor", "Monitor",
        "1% low FPS (qotishlarni ko'rsatadi)", "1% low FPS (shows stutter)", "GPU yuklamasi", "GPU load", "Video xotira (VRAM)", "Video memory (VRAM)", "GPU chastotasi", "GPU clock", "GPU ventilyatori", "GPU fan",
        "GPU quvvati (vatt)", "GPU power (watts)", "CPU yuklamasi", "CPU load", "CPU chastotasi", "CPU clock", "CPU quvvati (vatt)", "CPU power (watts)", "Operativ xotira (RAM)", "Memory (RAM)",
        "Windows diski: bo'sh joy", "Windows disk: free space", "Internet: yuklab olish tezligi", "Internet: download speed", "Internet: yuborish tezligi", "Internet: upload speed", "Soat", "Clock",
        "Yoniq", "Uptime", "Kompyuter yoniq turgan vaqt", "Time since the PC was started", "0.1% low FPS (oxirgi daqiqa)", "0.1% low FPS (last minute)", "O'rt", "Avg", "O'yindagi o'rtacha FPS", "Average FPS of the game",
        "Kadr", "Frame", "Kadr vaqti (ms)", "Frame time (ms)", "Kadr vaqti grafigi", "Frame time graph", "O'yin", "Game", "O'yin nomi", "Name of the game", "Vaqt", "Time", "O'yinda o'tgan vaqt", "Time in the game",
        "GPU eng issiq nuqtasi (hot spot)", "GPU hot spot", "Video xotira harorati", "Video memory temperature", "Video xotira chastotasi", "Video memory clock", "GPU nega sekinlashgan (NVIDIA)", "Why the GPU slows down (NVIDIA)",
        "Yadro", "Core", "Eng issiq yadro harorati", "Hottest core temperature", "Eng band yadro yuklamasi", "Busiest core load", "Yadrolar", "Cores", "Har yadro yuklamasi (ustunchalar)", "Load of every core (bars)",
        "CPU ventilyatori (RPM)", "CPU fan (RPM)", "Korpus", "Case", "Korpus ventilyatori (RPM)", "Case fan (RPM)", "Band", "Top", "Eng ko'p CPU yeyayotgan dastur", "Program using the most CPU",
        "RAM chastotasi", "RAM clock", "Eng ko'p RAM yeyayotgan dastur", "Program using the most RAM", "O'qish", "Read", "Disk: o'qish tezligi", "Disk: read speed", "Yozish", "Write", "Disk: yozish tezligi", "Disk: write speed",
        "Disk bandligi", "Disk activity", "SSD umri", "SSD life", "SSD sog'ligi (eng yomon disk)", "SSD health (worst disk)", "Internet: ping", "Internet: ping", "Yo'qolgan", "Lost", "Internet: yo'qolgan paketlar", "Internet: lost packets",
        "Bugun", "Today", "Internet: bugungi trafik", "Internet: traffic today", "Oy", "Month", "Internet: shu oydagi trafik", "Internet: traffic this month", "Wi-Fi signali", "Wi-Fi signal", "Batareya", "Battery",
        "Batareya: quvvati (minus = sarflanyapti)", "Battery: power (minus = in use)", "Qoldi", "Left", "Batareya: qolgan vaqt", "Battery: time left", "Butun kompyuter vatti (taxminan)", "Watts of the whole PC (estimate)",
        "Tok", "Power", "Bugungi tok (taxminan)", "Electricity today (estimate)", "Monitor chastotasi", "Monitor refresh rate", "Ovoz", "Volume", "Ovoz balandligi", "Volume", "Sana", "Date", "{0}: disk, bo'sh joy", "Disk {0}: free space",
        " kVt\u00B7s", " kWh", " so'm", "",
        // settings window
        "Azizx PC Monitor sozlamalari", "Azizx PC Monitor settings", "Ko'rsatkichlar", "Rows", "Ko'rinish", "Look", "Joyi", "Position", "O'yinlar", "Games", "Tayyor va profil", "Presets", "Qurilma", "Devices", "Umumiy", "General", "Tayyor", "Done",
        "Belgilanganlari panelda ko'rinadi. Tartibini strelkalar bilan o'zgartir.", "Ticked rows are on the panel. Change the order with the arrows.", "Ko'rsatkichlar ro'yxati", "List of rows", "Yuqoriga", "Up", "Pastga", "Down",
        "Harorat", "Temperature", "\u00B0F da", "In \u00B0F", "Nomlari (GPU, CPU...)", "Names (GPU, CPU...)", "RAM va VRAM", "RAM and VRAM", "Bo'sh qolgani (GB)", "Free (GB)", "Band bo'lgani (GB)", "Used (GB)", "Band bo'lgani (%)", "Used (%)",
        "Xavfli bo'lsa rangi o'zgarsin (sariq, qizil)", "Change colour when risky (yellow, red)", " (bu kompyuterda yo'q)", " (not on this PC)",
        "Joylashuvi", "Layout", "Ustma-ust (stack)", "Stacked", "Yonma-yon (bitta qator)", "Side by side (one line)", "Jadval (bir necha ustun)", "Grid (several columns)", "Jadval ustunlari", "Grid columns", "Shrift", "Font", "O'lchami", "Size",
        "Fon shaffofligi", "Background fade", "Yozuv shaffofligi", "Text fade", "Burchak yumaloqligi", "Round corners", "Qatorlar orasi", "Row spacing", "Qalin yozuv", "Bold text", "Yozuv konturi", "Outline", "Mini grafik", "Mini graph",
        "Rang mavzusi", "Colours", "Tanla...", "Choose...", "Qora", "Dark", "Oq", "Light", "Yuqori kontrast", "High contrast", "Yashil neon", "Green neon", "Pushti", "Pink", "Fonsiz", "No background",
        "Yozuv rangi", "Text colour", "Nomlar rangi", "Name colour", "Fon rangi", "Background colour", "Grafik rangi", "Graph colour", "Ekranga moslashish", "Follow the screen", "O'chiq", "Off", "Oq yoki qora (eng aniq)", "White or black (clearest)", "Rasm rangiga mos", "Tinted like the picture",
        "Panelni sichqoncha bilan istalgan joyga sudra yoki pastdan joy tanla.", "Drag the panel with the mouse, or pick a place below.", "Tepa chap", "Top left", "Tepa o'rta", "Top centre", "Tepa o'ng", "Top right", "Chap o'rta", "Middle left", "Markaz", "Centre", "O'ng o'rta", "Middle right", "Past chap", "Bottom left", "Past o'rta", "Bottom centre", "Past o'ng", "Bottom right",
        "Avtomatik (brauzer tugmalarini yopmaydi)", "Automatic (keeps browser buttons free)", "Faqat to'liq ekran o'yin yoki video paytida ko'rinsin", "Show only during full-screen games and videos", "Bu oyna ochiq turganda panel baribir ko'rinadi.", "While this window is open the panel is shown anyway.",
        "Panel", "Panel", "Yashirish", "Hide", "Ko'rsatish", "Show", "Kichraytirish", "Shrink", "Kattalashtirish", "Expand", "Kichik panelda ro'yxatning birinchi 3 ta qatori qoladi.", "The small panel keeps the first 3 rows of the list.",
        "Tayyor ko'rinishlar (joyi o'zgarmaydi)", "Ready-made looks (the position stays)", "Oddiy", "Simple", "Minimal", "Minimal", "Geymer", "Gamer", "To'liq", "Full", "O'z profillaring", "Your own profiles",
        "Profil 1 ga saqlash", "Save to profile 1", "Profil 2 ga saqlash", "Save to profile 2", "Profil 3 ga saqlash", "Save to profile 3", "Profil 1 ni yoqish", "Load profile 1", "Profil 2 ni yoqish", "Load profile 2", "Profil 3 ni yoqish", "Load profile 3",
        "Yangilanish (soniya)", "Refresh (seconds)", "Sariq rang, harorat", "Yellow from", "Qizil rang, harorat", "Red from", "Tezkor tugmalar", "Hotkeys", "Kompyuter yonganda o'zi ishga tushsin", "Start with Windows", "Hammasini boshlang'ich holatga qaytarish", "Reset the panel to the first look",
        "O'yin ochilib-yopilganini o'zi sezsin", "Notice when a game starts and ends", "O'yin yopilganda hisobot chiqarsin", "Show a report when a game is closed", "O'yinlar tarixi", "Game history", "Alohida o'yin sozlamasi", "Settings for one game",
        "Bu dastur", "This program", "O'zi aniqlasin", "Decide by itself", "O'yin emas", "Not a game", "Ko'rinishi", "Its look", "O'zgarmasin", "No change", "Profil 1", "Profile 1", "Profil 2", "Profile 2", "Profil 3", "Profile 3",
        "Ro'yxatga o'yin qo'shish (.exe)", "Add a game to the list (.exe)", "O'yin yopilsa eski ko'rinish qaytadi.", "The old look comes back when the game is closed.", "Dastur", "Program",
        "Videokarta", "Video card", "O'zi tanlasin", "Automatic", "Ping manzili", "Ping address", "1 kVt\u00B7soat narxi (so'm)", "Price of 1 kWh", "Narx 0 bo'lsa, tok kVt\u00B7soatda ko'rinadi.", "With price 0 the power row shows kWh.",
        "Asosiy monitor", "Main monitor", "Oldingi oyna turgan monitor", "Monitor with the active window", "Panel monitori", "Panel on", "Yashirish tugmasi", "Hide key", "Kichraytirish tugmasi", "Shrink key", "Sozlamalar tugmasi", "Settings key",
        "Qizil haroratdan oshsa ovoz bersin", "Beep above the red temperature", "CSV faylga yozish", "Log to a CSV file", "Yozilmasin", "Off", "Doim", "Always", "Faqat o'yinda", "Only in games", "Fayllar: Hujjatlar\\PC Monitor", "Files: Documents\\PC Monitor",
        "Ko'rinishni faylga saqlash", "Save the look as a file", "Fayldan yuklash", "Load from a file", "Yangi versiya chiqsa xabar bersin", "Tell me about new versions", "Versiya {0}, yuklab olish sahifasi", "Version {0}, download page", "Yangi versiya {0} chiqdi, yuklab olish", "New version {0} is out, download",
        "PC Monitor ko'rinishi (*.pcmonitor)|*.pcmonitor", "PC Monitor look (*.pcmonitor)|*.pcmonitor", "ko'rinish", "look", "Bu fayl PC Monitor ko'rinishi emas.", "This file is not a PC Monitor look.",
        "Tugmalardan biri boshqa dasturda band, \"Qurilma\" sahifasida o'zgartir", "Another program uses one of the keys, change it under \"Devices\"", "{0}: yashirish, {1}: kichraytirish, {2}: sozlamalar", "{0}: hide, {1}: shrink, {2}: settings", "yo'q", "none",
        "Til", "Language", "Windows tiliga qarab", "Like Windows", "O'zbekcha", "O'zbekcha", "English", "English", "Oyna rangi", "Window colours", "Windows'ga qarab", "Like Windows",
        // tray and other windows
        "Sozlamalar", "Settings", "Panelni yashirish", "Hide the panel", "Panelni ko'rsatish", "Show the panel", "Panelni kichraytirish", "Shrink the panel", "Panelni kattalashtirish", "Expand the panel", "Dasturdan chiqish", "Exit", "Yangi versiya {0} chiqdi. Yuklab olish uchun bosing.", "Version {0} is out. Click to download.",
        "{0} soat {1} daqiqa", "{0} h {1} min", "{0} daqiqa {1} soniya", "{0} min {1} s", "{0} soniya", "{0} s", "  (eng yuqori {0})", "  (highest {0})",
        "O'yin hisoboti", "Game report", "O'yin ochiq turgan vaqt", "Time open", "Shundan o'ynalgani", "Time played", "O'rtacha FPS", "Average FPS", "1% low FPS", "1% low FPS", "0.1% low FPS", "0.1% low FPS", "GPU harorati", "GPU temperature", "CPU harorati", "CPU temperature",
        "Eng ko'p RAM", "Most RAM", "Eng ko'p VRAM", "Most VRAM", "CPU va GPU quvvati", "CPU and GPU power", "Sarflangan tok", "Electricity used", " kVt\u00B7soat", " kWh", "Yopish", "Close", "Nusxa olish", "Copy", "Tarix", "History",
        "Hali o'yin yo'q. O'yin yopilgach shu yerda ko'rinadi.", "No games yet. They appear here after you close one.", "{0} ta o'yin, jami {1}. To'liq ko'rish uchun ikki marta bosing.", "{0} games, {1} in total. Double-click one to see everything.", "Qachon", "When", "O'ynalgan", "Played", "1% low", "1% low",
        "Azizx PC Monitor tayyor", "Azizx PC Monitor is ready", "Panel ekranning o'ng tepasida turadi. Qanday ko'rinsin?", "The panel sits in the top right corner. How should it look?", "Oddiy: FPS, GPU, CPU, RAM, disk", "Simple: FPS, GPU, CPU, RAM, disk", "Minimal: bitta kichik qator, FPS, GPU, CPU", "Minimal: one small line, FPS, GPU, CPU",
        "Geymer: FPS, kadr grafigi, harorat, vatt", "Gamer: FPS, frame graph, temperatures, watts", "To'liq: jadval, ko'proq ma'lumot", "Full: a grid with more rows", "Sozlamalar: {0} yoki soat yonidagi belgi.", "Settings: {0} or the icon next to the clock.", "Boshlash", "Start",
        // why the video card slows down
        "issiqlik", "heat", "vatt", "watts", "drayver", "driver",
        // setup
        "Azizx PC Monitor'ni o'chirish", "Remove Azizx PC Monitor", "Azizx PC Monitor o'rnatish", "Azizx PC Monitor setup", "Dastur va uning avtomatik ishga tushishi o'chiriladi. Sozlamalaringiz va o'yinlar tarixi qoladi.", "The program and its automatic start are removed. Your settings and game history stay.",
        "GPU, CPU, RAM, harorat va FPS ekran burchagida. O'yin yopilganda hisobot chiqaradi.", "GPU, CPU, RAM, temperatures and FPS in the corner of the screen, and a report when you close a game.", "PawnIO drayveri bor", "PawnIO driver is installed", "PawnIO drayverini ham o'rnatish (tavsiya qilinadi)", "Install the PawnIO driver too (recommended)",
        "CPU harorati, vatti va ventilyatorlarni o'qish uchun kerak. Bu ochiq kodli alohida dastur (pawnio.eu), rasmiy sahifasidan yuklanadi (internet kerak). Usiz qolgan hamma narsa ishlaydi.", "Needed to read CPU temperature, power and fans. A separate open-source program (pawnio.eu), downloaded from its official page. Everything else works without it.",
        "Joyi: {0}", "Folder: {0}", "O'chirish", "Remove", "O'rnatish", "Install", "O'chirildi.", "Removed.", "Tayyor. Panel ekranning o'ng tepasida.", "Done. The panel is in the top right corner.", "O'rnatildi. {0}", "Installed. {0}", "Bo'lmadi: {0}", "Failed: {0}",
        ".NET Framework 4.7.2 yoki yangirog'i kerak. Windows'ni yangilang.", ".NET Framework 4.7.2 or newer is needed. Please update Windows.", "Eski nusxa to'xtatilmoqda...", "Stopping the old copy...", "Fayllar yozilmoqda...", "Writing files...", "PawnIO yuklanmoqda...", "Downloading PawnIO...",
        "PawnIO o'rnatilmadi, CPU harorati ko'rinmaydi: {0}", "PawnIO was not installed, so CPU temperature is missing: {0}", "Sozlanmoqda...", "Setting up...", "yuklangan fayl kutilganidek emas", "the downloaded file is not the expected one"
    });
    static Dictionary<string, string> Make(string[] s) { var d = new Dictionary<string, string>(); for (int i = 0; i < s.Length; i += 2) d[s[i]] = s[i + 1]; return d; }
}
