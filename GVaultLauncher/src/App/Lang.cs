using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GVault
{
    /// <summary>
    /// The words on screen. The English text is the key, so the code stays readable and a missing
    /// translation shows English instead of nothing. Names of games, stores and consoles are not translated.
    /// </summary>
    public static class Lang
    {
        /// <summary>What Settings.Language can be, and what each calls itself.</summary>
        public static readonly string[] All = { "English", "Arabic" }, Own = { "English", "العربية" };

        /// <summary>Arabic is on: words come from the table below and the interface runs right to left.</summary>
        public static bool Rtl { get; private set; }

        /// <summary>Texts that were asked for but are not in the table. Read by the self-test.</summary>
        public static readonly HashSet<string> Missing = new HashSet<string>();

        public static void Use(string language) { Rtl = language == "Arabic"; }

        /// <summary>A text of the interface.</summary>
        public static string T(string english)
        {
            string s;
            if (!Rtl || string.IsNullOrEmpty(english)) return english;
            if (Arabic.TryGetValue(english, out s)) return s;
            lock (Missing) Missing.Add(english);
            return english;
        }

        /// <summary>A text with names or numbers in it.</summary>
        public static string F(string english, params object[] parts)
        {
            return string.Format(CultureInfo.InvariantCulture, T(english), parts.Select(p => p is string ? Name((string)p) : p).ToArray());
        }

        /// <summary>A name that may also be one of ours, such as "Steam" or "Added by you".</summary>
        public static string Maybe(string s)
        {
            string a;
            return Rtl && s != null && Arabic.TryGetValue(s, out a) ? a : Name(s);
        }

        const char Mark = '\u200E', After = '\u200F'; // invisible, read as a Latin and an Arabic letter

        /// <summary>Text from elsewhere. In Arabic, keeps the full stop or "!" of a Latin name on its right side, and a number after it apart.</summary>
        public static string Name(string s) { return Foreign(s) && s[0] != Mark ? Mark + s + Mark + After : s; }

        /// <summary>Latin text on an Arabic page.</summary>
        public static bool Foreign(string s) { return Rtl && !string.IsNullOrEmpty(s) && s.Any(IsLatin) && !s.Any(IsArabic); }

        static bool IsLatin(char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '\u00C0' && c <= '\u024F'); }
        public static bool IsArabic(char c) { return (c >= '\u0600' && c <= '\u06FF') || (c >= '\u0750' && c <= '\u077F') || (c >= '\uFB50' && c <= '\uFEFC'); }

        /// <summary>Numbers and signs that belong together, such as -50%.</summary>
        public static string Number(string s) { return Rtl ? Mark + s + Mark : s; }

        // ------------------------------------------------------------ Time

        static readonly string[] Months = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };

        public static string Date(DateTime t)
        {
            return Rtl ? t.Day + " " + Months[t.Month - 1] + " " + t.Year : t.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        }

        static readonly string[] Days = { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
        /// <summary>With the day of the week, for the clock: Sun, Dec 27, 2026.</summary>
        public static string LongDate(DateTime t)
        {
            return Rtl ? Days[(int)t.DayOfWeek] + "، " + Date(t) : t.ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        public static string Time(DateTime t, bool whole)
        {
            if (whole || !Rtl) return t.ToString(whole ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);
            return t.ToString("h:mm", CultureInfo.InvariantCulture) + (t.Hour < 12 ? " ص" : " م");
        }

        /// <summary>Arabic counts one, two, a few (3 to 10) and many differently.</summary>
        static string Count(long n, string one, string two, string few, string many)
        {
            if (n == 1) return one;
            if (n == 2) return two;
            return n + " " + (n % 100 >= 3 && n % 100 <= 10 ? few : many);
        }

        static string Minutes(long n) { return Count(n, "دقيقة", "دقيقتان", "دقائق", "دقيقة"); }
        static string Hours(long n) { return Count(n, "ساعة", "ساعتان", "ساعات", "ساعة"); }

        public static string Games(long n) { return Rtl ? Count(n, "لعبة واحدة", "لعبتان", "ألعاب", "لعبة") : n == 1 ? "1 game" : n + " games"; }

        public static string PlayTime(long s)
        {
            if (s < 60) return T(s <= 0 ? "Not played yet" : "Under a minute");
            long h = s / 3600, m = s % 3600 / 60;
            if (!Rtl) return h == 0 ? m + " min" : h + " h " + m + " min";
            return h == 0 ? Minutes(m) : m == 0 ? Hours(h) : Hours(h) + " و" + Minutes(m);
        }

        /// <summary>For small boxes.</summary>
        public static string ShortTime(long s)
        {
            string h = Rtl ? " س " : "h ", m = Rtl ? " د" : "m";
            return s < 3600 ? s / 60 + m : s / 3600 + h + s % 3600 / 60 + m;
        }

        public static string DaysAgo(int n) { return Rtl ? "منذ " + Count(n, "يوم", "يومين", "أيام", "يومًا") : n + " days ago"; }
        public static string HoursAgo(int n) { return Rtl ? "منذ " + Count(n, "ساعة", "ساعتين", "ساعات", "ساعة") : n + " h ago"; }

        public static string Games(int n) { return Rtl ? Count(n, "لعبة واحدة", "لعبتان", "ألعاب", "لعبة") : n == 1 ? "1 game" : n + " games"; }
        /// <summary>So many days one after the other, two at least.</summary>
        public static string Streak(int n) { return !Rtl ? "You played " + n + " days in a row" : n == 2 ? "لعبت يومين متتاليين" : n % 100 >= 3 && n % 100 <= 10 ? "لعبت " + n + " أيام متتالية" : "لعبت " + n + " يومًا متتاليًا"; }
        /// <summary>A day of the week in one letter.</summary>
        public static string Day(DayOfWeek d) { return (Rtl ? "ح ن ث ر خ ج س" : "S M T W T F S").Split(' ')[(int)d]; }
        /// <summary>Whole hours, for very large letters.</summary>
        public static string LongTime(long s) { return s < 3600 ? ShortTime(s) : s / 3600 + (Rtl ? " س" : " h"); }

        // ------------------------------------------------------------ Words

        public static readonly Dictionary<string, string> Arabic = new Dictionary<string, string>
        {
            // Places and common buttons
            { "Change the keys", "تغيير الأزرار" },
            { "Every action can have another key or controller button.", "يمكن إعطاء كل أمر زرًا آخر في لوحة المفاتيح أو يد التحكم." },
            { "Up", "أعلى" },
            { "Down", "أسفل" },
            { "Left", "يسار" },
            { "Right", "يمين" },
{ "Your own", "أزرارك" },
            { "Controller", "يد التحكم" },
            { "Back to the first keys", "إعادة الأزرار الأولى" },
            { "Choose one, then press the new key. If it is taken, the two change places.", "اختر واحدًا ثم اضغط الزر الجديد. إذا كان مستخدمًا فسيتبادلان المكان." },
            { "Now press the new key on the keyboard.", "اضغط الآن الزر الجديد في لوحة المفاتيح." },
            { "Now press the new button on the controller.", "اضغط الآن الزر الجديد في يد التحكم." },
            { "Press a key...", "اضغط زرًا..." },
            { "Press a button...", "اضغط زر اليد..." },
            { "Section before", "القسم السابق" },
            { "Hub", "المركز" },
            { "Games", "الألعاب" },
            { "Apps", "التطبيقات" },
            { "Library", "المكتبة" },
            { "Store", "المتجر" },
            { "Search", "بحث" },
            { "Settings", "الإعدادات" },
            { "Menu", "القائمة" },
            { "Play", "تشغيل" },
            { "Open", "فتح" },
            { "Resume", "متابعة" },
            { "Details", "التفاصيل" },
            { "Select", "اختيار" },
            { "Options", "خيارات" },
            { "Back", "رجوع" },
            { "Close", "إغلاق" },
            { "Cancel", "إلغاء" },
            { "Remove", "إزالة" },
            { "OK", "حسنًا" },
            { "Filter", "تصفية" },
            { "Read", "قراءة" },
            { "Switch page", "تبديل الصفحة" },
            { "Switch section", "تبديل القسم" },
            { "Open in Steam", "فتح في Steam" },
            { "Loading...", "جارٍ التحميل..." },

            // Start and greetings
            { "Welcome back", "أهلًا بعودتك" },
            { "Welcome", "أهلًا وسهلًا" },
            { "Create your profile", "أنشئ ملفك الشخصي" },
            { "You can change both later in Settings.", "يمكنك تغيير الاسم والشعار لاحقًا من الإعدادات." },
            { "What's your name?", "ما اسمك؟" },
            { "Type your name", "اكتب اسمك" },
            { "Choose your logo", "اختر شعارك" },
            { "The plus opens a picture from this PC.", "علامة + تفتح صورة من هذا الجهاز." },
            { "Your own picture", "صورة من عندك" },
            { "Continue", "متابعة" },
            { "Press", "اضغط" },
            { "Click", "انقر" },
            { "to continue", "للمتابعة" },
            { "Up late", "سهرة سعيدة" },
            { "Good morning", "صباح الخير" },
            { "Good afternoon", "طاب نهارك" },
            { "Good evening", "مساء الخير" },

            // Home and game pages
            { "Every game on this PC, sorted and searchable.", "كل الألعاب على هذا الجهاز، مرتبة وسهلة البحث." },
            { "Add a game", "إضافة لعبة" },
            { "Add an app", "إضافة تطبيق" },
            { "Pick any program or shortcut, or drop files onto this window.", "اختر أي برنامج أو اختصار، أو أفلت الملفات على هذه النافذة." },
            { "Close game", "إغلاق اللعبة" },
            { "Status", "الحالة" },
            { "Running now", "قيد التشغيل الآن" },
            { "Playtime", "وقت اللعب" },
            { "None yet", "لا يوجد بعد" },
            { "Last played", "آخر لعب" },
            { "Last opened", "آخر فتح" },
            { "Platform", "المنصة" },
            { "Achievements", "الإنجازات" },
            { "Trophies", "الكؤوس" },
            { "Not played yet", "لم تُلعب بعد" },
            { "Never", "لا يوجد بعد" },
            { "Today", "اليوم" },
            { "Yesterday", "أمس" },
            { "Just now", "الآن" },
            { "Added by you", "مضافة يدويًا" },
            { "Emulated", "ألعاب المحاكاة" },
            { "Emulator", "المحاكي" },
            { "{0}  \u00B7  Trailer", "{0}  \u00B7  الإعلان" },

            // Achievements page
            { "All", "الكل" },
            { "Unlocked", "مفتوح" },
            { "Locked", "مقفل" },
            { "{0} of {1}", "{0} من {1}" },
            { "{0} to {1} of {2}", "{0} إلى {1} من {2}" },
            { "No achievements found on this PC for this game.", "لا توجد إنجازات لهذه اللعبة على هذا الجهاز." },
            { "Nothing unlocked yet.", "لم يُفتح أي إنجاز بعد." },
            { "You have unlocked everything.", "كل الإنجازات مفتوحة." },
            { "Hidden", "مخفي" },
            { "Unlock it to see what it is.", "يظهر وصفه بعد فتحه." },
            { "Platinum", "بلاتيني" },
            { "Gold", "ذهبي" },
            { "Green", "أخضر" },
            { "Home", "الرئيسية" },
            { "Next page", "الصفحة التالية" },
            { "Silver", "فضي" },
            { "Bronze", "برونزي" },

            // Library
            { "Favorites", "المفضلة" },
            { "Recent", "الأحدث لعبًا" },
            { "Name", "الاسم" },
            { "Most played", "الأكثر لعبًا" },
            { "Newest", "الأحدث إضافة" },
            { "Search your library", "البحث في المكتبة" },
            { "\u201C{0}\u201D", "«{0}»" },
            { "Nothing matches \u201C{0}\u201D.", "لا توجد نتائج لـ «{0}»." },
            { "No games here yet. Add one, or add a games folder in Settings.", "لا توجد ألعاب هنا بعد. أضف لعبة، أو أضف مجلد ألعاب من الإعدادات." },

            // Hub
            { "Library news", "أخبار ألعابك" },
            { "Latest news", "آخر الأخبار" },
            { "in {0}", "في {0}" },
            { "Next part", "القسم التالي" },
            { "Your latest games", "أحدث ألعابك" },
            { "Type to search", "اكتب للبحث" },
            { "All games", "كل الألعاب" },
            { "New here", "لاعب جديد" },
            { "Retro explorer", "عاشق الكلاسيكيات" },
            { "Variety gamer", "لاعب متنوع" },
            { "Collector", "جامع ألعاب" },
            { "All-rounder", "لاعب شامل" },
            { "PC gamer", "لاعب PC" },
            { "Total play time: {0}", "إجمالي وقت اللعب: {0}" },
            { "Time this month", "وقت هذا الشهر" },
            { "Played this month", "لُعبت هذا الشهر" },
            { "Never played", "لم تُلعب بعد" },
            { "No news for your games", "لا أخبار عن ألعابك" },
            { "News could not be loaded", "تعذّر تحميل الأخبار" },
            { "From Steam", "من Steam" },
            { "Check your connection", "تحقق من الاتصال" },
            { "Nothing to show right now.", "لا يوجد ما يُعرض الآن." },

            // Store
            { "Steam Store", "متجر Steam" },
            { "Deals", "العروض" },
            { "New", "الجديد" },
            { "Popular", "الأكثر رواجًا" },
            { "Upcoming", "القادم" },
            { "Spotlight", "تحت الضوء" },
            { "Free", "مجاني" },
            { "Coming soon", "قريبًا" },
            { "The store could not be loaded. Check your connection and try again.", "تعذّر تحميل المتجر. تحقق من الاتصال وحاول مرة أخرى." },

            // On-screen keyboard
            { "Shift", "Shift" },
            { "Space", "مسافة" },
            { "Delete", "حذف" },
            { "Clear", "مسح" },
            { "Done", "تم" },
            { "Type", "كتابة" },
            { "Letters", "الحروف" },
            { "Keep browsing", "متابعة التصفح" },

            // Settings
            { "Profile", "الملف الشخصي" },
            { "Shown when you start and on your hub.", "يظهر عند البدء وفي المركز." },
            { "Picture", "الصورة" },
            { "A ready-made logo, or a picture of your own.", "شعار جاهز أو صورة من عندك." },
            { "Change", "تغيير" },
            { "Welcome screen", "شاشة الترحيب" },
            { "Greets you when the launcher starts.", "ترحب بك عند تشغيل البرنامج." },
            { "Look", "المظهر" },
            { "Language", "اللغة" },
            { "English or Arabic. Changes right away.", "العربية أو الإنجليزية (English). يتغير فورًا." },
            { "Theme", "السمة" },
            { "How the pages look, and the menu music. The color stays.", "شكل الصفحات وموسيقى القائمة. يبقى اللون كما هو." },
            { "Color", "اللون" },
            { "The light, the edges and the waves of the welcome screen. Works with every theme.", "الضوء والحواف وأمواج شاشة الترحيب. يعمل مع كل السمات." },
            { "Classic", "الكلاسيكية" },
            { "White", "أبيض" },
            { "Red", "أحمر" },
            { "Pink", "وردي" },
            { "Midnight", "منتصف الليل" },
            { "Ember", "الجمر" },
            { "Aurora", "الشفق" },
            { "Violet", "البنفسجي" },
            { "Graphite", "الجرافيت" },
            { "Extras", "إضافات" },
            { "You", "أنت" },
            { "Sky", "السماء" },
            { "Horizon", "الأفق" },
            { "Tiles", "المربعات" },
            { "Still water", "الماء الساكن" },
            { "No games yet", "لا توجد ألعاب بعد" },
            { "Last played today", "آخر لعب اليوم" },
            { "Last played yesterday", "آخر لعب أمس" },
            { "Last played {0}", "آخر لعب {0}" },
            { "{0} in your library", "{0} في مكتبتك" },
            { "of {0}", "من {0}" },
            { "This week", "هذا الأسبوع" },
            { "{0} this week", "{0} هذا الأسبوع" },
            { "What do you want to play?", "ماذا تريد أن تلعب؟" },
            { "Sorted by", "الترتيب" },
            { "Next section", "القسم التالي" },
            { "Games in {0}", "ألعاب {0}" },
            { "Last used", "آخر استخدام" },
            { ", ", "، " },
            { "No games for it yet. Add their folder in Settings.", "لا توجد ألعاب له بعد. أضف مجلدها من الإعدادات." },
            { "Best match", "أفضل نتيجة" },
            { "Also found", "نتائج أخرى" },
            { "Favorite", "مفضلة" },
            { "More", "المزيد" },
            { "Now playing", "يعمل الآن" },
            { "None on this PC", "لا توجد على هذا الجهاز" },
            { "This game has no song yet", "لا توجد أغنية لهذه اللعبة بعد" },
            { "Next platform", "المنصة التالية" },
            { "Game tiles", "أغلفة الألعاب" },
            { "How big the games are, on every page that shows them.", "حجم الألعاب في كل صفحة تعرضها." },
            { "Small", "صغير" },
            { "Medium", "متوسط" },
            { "Large", "كبير" },
            { "Full screen", "ملء الشاشة" },
            { "F11 also switches this.", "يمكن تبديله أيضًا بالمفتاح F11." },
            { "24-hour clock", "نظام 24 ساعة" },
            { "Background", "الخلفية" },
            { "Moving background", "خلفية متحركة" },
            { "Everything below, and the moving light. Turn off to save a little power.", "كل ما يلي، والأضواء المتحركة. أوقفها لتوفير بعض الطاقة." },
            { "Game background", "خلفية اللعبة" },
            { "MP4 video: a short, silent part of the game's trailer. 3D picture: the game's own picture, moving in depth.", "فيديو MP4: جزء قصير صامت من إعلان اللعبة. صورة ثلاثية الأبعاد: صورة اللعبة نفسها تتحرك بعمق." },
            { "3D picture", "صورة ثلاثية الأبعاد" },
            { "MP4 video", "فيديو MP4" },
            { "3D picture movement", "حركة الصورة ثلاثية الأبعاد" },
            { "How far the 3D picture moves.", "مدى حركة الصورة ثلاثية الأبعاد." },
            { "Picture upscaler", "تحسين دقة الصور" },
            { "AI makes old and small background pictures large and sharp, once for each game, on this PC.", "الذكاء الاصطناعي يجعل صور الخلفية القديمة والصغيرة كبيرة وواضحة، مرة واحدة لكل لعبة، على هذا الجهاز." },
            { "Sharper pictures", "صور أوضح" },
            { "AI makes old and small background pictures large and sharp.", "الذكاء الاصطناعي يجعل صور الخلفية القديمة والصغيرة كبيرة وواضحة." },
            { "Pictures stay as they are.", "تبقى الصور كما هي." },
            { "Full HD, for most screens.", "دقة Full HD، لمعظم الشاشات." },
            { "Sharper, for 1440p screens.", "أوضح، لشاشات 1440p." },
            { "The sharpest, for 4K screens and TVs.", "الأوضح، لشاشات وتلفزيونات 4K." },
            { "Best for this PC", "الأنسب لهذا الجهاز" },
            { "Your screen", "شاشتك" },
            { "Upscaled", "بعد التحسين" },
            { "Making it sharp...", "جارٍ التحسين..." },
            { "Old picture", "صورة قديمة" },
            { "Background blur", "ضبابية الخلفية" },
            { "Softens the picture and video behind a game.", "تنعّم الصورة والفيديو خلف اللعبة." },
            { "Sound", "الصوت" },
            { "Sound settings", "إعدادات الصوت" },
            { "Adjust each volume and hear the change.", "اضبط كل صوت واسمع الفرق فورًا." },
            { "Effects", "المؤثرات" },
            { "Preview sound", "تجربة الصوت" },
            { "Adjust", "ضبط" },
            { "Welcome back, {0}", "أهلًا بعودتك، {0}" },
            { "Skip setup", "تخطي الإعداد" },
            { "Finish", "إنهاء" },
            { "Behind your games", "خلفية ألعابك" },
            { "What you see when you stop on a game. It is also in Settings.", "ما تراه عند التوقف على لعبة. وتجده أيضًا في الإعدادات." },
            { "A short, silent part of the game's trailer. Uses the internet.", "جزء قصير صامت من إعلان اللعبة. يحتاج إلى الإنترنت." },
            { "The game's own picture, moving in depth.", "صورة اللعبة نفسها تتحرك بعمق." },
            { "Still picture", "صورة ثابتة" },
            { "Nothing moves. Best for a weak PC or a laptop on battery.", "لا شيء يتحرك. الأفضل لجهاز ضعيف أو لابتوب على البطارية." },
            { "A few last things", "لمسات أخيرة" },
            { "Everything else is in Settings, whenever you want it.", "كل شيء آخر تجده في الإعدادات متى أردت." },
            { "G-Port opens when you turn on the PC.", "يفتح G-Port عند تشغيل الجهاز." },
            { "Shows 18:30 instead of 6:30.", "يعرض 18:30 بدلًا من 6:30." },
            { "Next", "التالي" },
            { "Game music volume", "مستوى موسيقى الألعاب" },
            { "The music each game plays when you stop on it.", "الموسيقى التي تُشغَّل عند التوقف على كل لعبة." },
            { "Menu music volume", "مستوى موسيقى القائمة" },
            { "Effects volume", "مستوى المؤثرات" },
            { "Game music", "موسيقى اللعبة" },
            { "Change a game's track from its Options menu, or put a file named after the game in data\\music.", "غيّر مقطع أي لعبة من قائمة الخيارات، أو ضع ملفًا باسم اللعبة في المجلد \u200Edata\\music\u200E." },
            { "Find game music online", "البحث عن الموسيقى عبر الإنترنت" },
            { "When a game's own files have no menu song: soundtracks, music by the community, then the trailer.", "إذا لم توجد موسيقى القائمة في ملفات اللعبة: الموسيقى التصويرية، ثم موسيقى المجتمع، ثم الإعلان." },
            { "Menu music", "موسيقى القائمة" },
            { "The theme's song, or a track of your own.", "أغنية السمة، أو مقطع من عندك." },
            { "Theme's song", "أغنية السمة" },
            { "Shizuka Night", "شيزوكا ليلاً" },
            { "Online", "متصل" },
            { "Messages", "الرسائل" },
            { "New: {0}", "الجديد: {0}" },
            { "Nothing new yet", "لا جديد بعد" },
            { "From your hub and the store", "من المركز والمتجر" },
            { "The lantern, the scarf and the snow.", "الفانوس والوشاح والثلج." },
            { "No apps here yet. Add a program in Settings, under Library.", "لا توجد تطبيقات هنا بعد. أضف برنامجًا من الإعدادات، تحت المكتبة." },
            { "Developer", "المطور" },
            { "How the pages look, and the menu music.", "شكل الصفحات وموسيقى القائمة." },
            { "Keys and buttons", "المفاتيح والأزرار" },
            { "What every key, mouse button and controller button does.", "وظيفة كل مفتاح وكل زر في الفأرة وذراع التحكم." },
            { "Controls", "التحكم" },
            { "Controller icons", "رموز ذراع التحكم" },
            { "Pick yours if a PlayStation pad shows Xbox buttons.", "حدّد نوع ذراعك إذا ظهرت أزرار Xbox مع ذراع PlayStation." },
            { "Automatic", "تلقائي" },
            { "Scan now", "فحص الآن" },
            { "Look for new and removed games.", "البحث عن الألعاب الجديدة والمحذوفة." },
            { "Scanning...", "جارٍ الفحص..." },
            { "Scan when starting", "الفحص عند التشغيل" },
            { "Download artwork", "تنزيل الصور" },
            { "Looks up covers and descriptions by title or disc serial.", "يبحث عن الأغلفة والأوصاف حسب الاسم أو رقم القرص." },
            { "Add a games folder", "إضافة مجلد ألعاب" },
            { "For games or emulators in unusual places.", "للألعاب أو المحاكيات في أماكن غير معتادة." },
            { "{0} added", "تمت إضافة {0}" },
            { "Remove an added folder", "إزالة مجلد مضاف" },
            { "Add a program", "إضافة برنامج" },
            { "Any .exe, shortcut or script.", "أي ملف \u200E.exe\u200E أو اختصار أو نص برمجي." },
            { "Emulators", "المحاكيات" },
            { "Limit the Games page", "تحديد عدد الألعاب في صفحة الألعاب" },
            { "Off: all your games are in the row. On: only the first 20, a short row that is quick to look through; the others are in the Library.", "إيقاف: كل ألعابك في الصف. تشغيل: أول 20 لعبة فقط، صف قصير يسهل تصفحه، والباقي في المكتبة." },
            { "Add an emulator", "إضافة محاكٍ" },
            { "If yours is not in the list, pick its program file.", "إذا لم يكن محاكيك في القائمة، فاختر ملف البرنامج الخاص به." },
            { "Which console does it play?", "ألعاب أي جهاز يشغّل؟" },
            { "Use as an emulator", "استخدامه كمحاكٍ" },
            { "{0} was added to your emulators", "أُضيف {0} إلى المحاكيات" },
            { "No emulators found", "لم يُعثر على محاكيات" },
            { "Add the folder that holds yours under Library.", "أضف المجلد الذي يحتويها من صفحة المكتبة." },
            { "System", "النظام" },
            { "Start with Windows", "التشغيل مع Windows" },
            { "Open data folder", "فتح مجلد البيانات" },
            { "Library, artwork, music and log.", "المكتبة والصور والموسيقى والسجل." },
            { "Return from a game", "العودة من اللعبة" },
            { "Hold the guide or PS button, or press Ctrl + Alt + Home.", "اضغط مطولًا على زر Xbox أو PS، أو اضغط \u200ECtrl + Alt + Home\u200E." },
            { "Under a minute", "أقل من دقيقة" },
            { "Go online", "الاتصال بالإنترنت" },
            { "Covers, music, news, offers. Off: no website is asked.", "الأغلفة والموسيقى والأخبار والعروض. عند الإيقاف لا يُتصل بأي موقع." },
            { "Offline. See Settings, System.", "غير متصل. انظر الإعدادات، النظام." },
            { "Press to look for a new one.", "اضغط للبحث عن إصدار جديد." },
            { "{0} is out", "صدر {0}" },
            { "New version", "إصدار جديد" },
            { "Looking for a new version...", "جارٍ البحث عن إصدار جديد..." },
            { "You have the newest version.", "لديك أحدث إصدار." },
            { "G-Port {0} is out. You find it in the menu.", "صدر G-Port {0}. تجده في القائمة." },
            { "G-Port {0} is out", "صدر G-Port {0}" },
            { "You have {0}. The download page opens in your browser. Your games, playtime and settings stay.", "لديك {0}. تُفتح صفحة التنزيل في المتصفح. تبقى ألعابك ووقت لعبك وإعداداتك." },
            { "Not now", "ليس الآن" },
            { "Open the page", "فتح الصفحة" },
            { "Some of your data was damaged", "تلف جزء من بياناتك" },
            { "The damaged files are kept in the folder \"damaged\", beside your library.", "الملفات التالفة محفوظة في المجلد \"damaged\" بجانب مكتبتك." },
            { "{0}: G-Port went back to the copy of {1}.", "{0}: عاد G-Port إلى نسخة {1}." },
            { "{0}: no good copy was left, so it starts anew.", "{0}: لم تبقَ نسخة سليمة، لذلك تبدأ من جديد." },
            { "Your library", "مكتبتك" },
            { "Your settings", "إعداداتك" },
            { "Your play history", "سجل لعبك" },
            { "Version", "الإصدار" },
            { "Credits", "شكر وتقدير" },
            { "This build is inspired by Crusher9games.", "هذا الإصدار مستوحى من Crusher9games." },
            { "It is also inspired by Playnite, a free, open-source launcher that brings all your games into one library.", "وهو مستوحى أيضًا من Playnite، وهو مشغل ألعاب مجاني ومفتوح المصدر يجمع كل ألعابك في مكتبة واحدة." },
            { "A theme for Playnite.", "سمة لبرنامج Playnite." },
            { "On", "مفعّل" },
            { "Off", "معطّل" },

            // List of controls
            { "Device", "الجهاز" },
            { "Keyboard", "لوحة المفاتيح" },
            { "Mouse", "الفأرة" },
            { "Move", "التنقل" },
            { "Select, open details", "اختيار وفتح التفاصيل" },
            { "Play right away", "تشغيل فوري" },
            { "Game options", "خيارات اللعبة" },
            { "Switch section or filter", "تبديل القسم أو التصفية" },
            { "or just type", "أو اكتب مباشرة" },
            { "Library, next filter", "المكتبة، التصفية التالية" },
            { "Hold", "اضغط مطولًا" },
            { "Add or remove favorite", "إضافة للمفضلة أو إزالة" },
            { "Go to a page in the top bar", "فتح صفحة من الشريط العلوي" },
            { "to", "إلى" },
            { "or", "أو" },
            { "First or last game", "أول لعبة أو آخر لعبة" },
            { "This page", "هذه الصفحة" },
            { "on its name", "على الاسم" },

            // Menus
            { "Your profile", "ملفك الشخصي" },
            { "Change name", "تغيير الاسم" },
            { "Choose picture", "اختيار صورة" },
            { "Remove picture", "إزالة الصورة" },
            { "Open hub", "فتح المركز" },
            { "Your name", "الاسم" },
            { "Add to favorites", "إضافة إلى المفضلة" },
            { "Remove from favorites", "إزالة من المفضلة" },
            { "Rename", "إعادة تسمية" },
            { "Choose cover", "اختيار غلاف" },
            { "Choose background", "اختيار خلفية" },
            { "Find another background", "البحث عن خلفية أخرى" },
            { "Looking for a picture...", "جارٍ البحث عن صورة..." },
            { "Background video", "فيديو الخلفية" },
            { "Reset and reload artwork", "إعادة تحميل الصور" },
            { "Launch options", "خيارات التشغيل" },
            { "Extra launch options", "خيارات تشغيل إضافية" },
            { "Move to Games", "نقل إلى الألعاب" },
            { "Move to Apps", "نقل إلى التطبيقات" },
            { "Open file location", "فتح موقع الملف" },
            { "Show in library", "إظهار في المكتبة" },
            { "Hide from library", "إخفاء من المكتبة" },
            { "Remove from library", "إزالة من المكتبة" },
            { "Remove {0}?", "إزالة {0}؟" },
            { "It leaves this library along with its playtime. Its files stay on your PC.", "ستُزال من المكتبة مع وقت اللعب. تبقى ملفاتها على جهازك." },
            { "Another part of the trailer", "جزء آخر من الإعلان" },
            { "Use a video from this PC", "استخدام فيديو من هذا الجهاز" },
            { "Picture only", "صورة فقط" },
            { "Moving background is off in Settings > Background", "الخلفية المتحركة معطّلة في الإعدادات" },
            { "Set to 3D picture in Settings > Background", "محدد في الإعدادات: صورة ثلاثية الأبعاد" },
            { "Plays without sound", "يُعرض بدون صوت" },
            { "Find music online", "البحث عن موسيقى عبر الإنترنت" },
            { "Song, soundtrack or artist", "أغنية أو موسيقى تصويرية أو فنان" },
            { "Use a file from this PC", "استخدام ملف من هذا الجهاز" },
            { "Choose automatically", "اختيار تلقائي" },
            { "No music for this game", "بدون موسيقى لهذه اللعبة" },
            { "Nothing set", "لا يوجد" },
            { "Now: {0}", "الآن: {0}" },
            { "Pick a track", "اختيار مقطع" },
            { "It plays right away", "يبدأ تشغيله فورًا" },
            { "Remove a folder", "إزالة مجلد" },
            { "Nothing on disk is deleted", "لن يُحذف أي شيء من القرص" },
            { "Browse the launcher", "تصفح البرنامج" },
            { "Close {0}?", "إغلاق {0}؟" },
            { "Anything you haven't saved in the game will be lost.", "ستفقد أي تقدم لم تحفظه في اللعبة." },
            { "Keep playing", "متابعة اللعب" },
            { "Minimize", "تصغير" },
            { "Power", "الطاقة" },
            { "Exit {0}", "الخروج من {0}" },
            { "Sleep", "سكون" },
            { "Restart PC", "إعادة تشغيل الجهاز" },
            { "Restart this PC?", "إعادة تشغيل هذا الجهاز؟" },
            { "Restart", "إعادة التشغيل" },
            { "Shut down PC", "إيقاف تشغيل الجهاز" },
            { "Shut down this PC?", "إيقاف تشغيل هذا الجهاز؟" },
            { "Shut down", "إيقاف التشغيل" },
            { "Save your work in other programs first.", "احفظ عملك في البرامج الأخرى أولًا." },

            // File windows
            { "Background video for {0}", "فيديو خلفية {0}" },
            { "Music for {0}", "موسيقى {0}" },
            { "Choose menu music", "اختيار موسيقى القائمة" },
            { "Choose your picture", "اختيار صورتك" },
            { "Choose a cover", "اختيار غلاف" },
            { "Choose a background", "اختيار خلفية" },
            { "Choose a folder that holds games or emulators", "اختر مجلدًا يحتوي على ألعاب أو محاكيات" },
            { "Videos", "فيديو" },
            { "Music", "موسيقى" },
            { "Pictures", "صور" },
            { "Programs and shortcuts", "برامج واختصارات" },

            // Finding what games need
            { "Getting your games ready", "جارٍ تجهيز ألعابك" },
            { "G-Port finds the cover, background and music of every game.", "يبحث G-Port عن غلاف كل لعبة وخلفيتها وموسيقاها." },
            { "Looking for your games...", "جارٍ البحث عن ألعابك..." },
            { "No games were found yet. You can add a folder in Settings.", "لم يُعثر على ألعاب بعد. يمكنك إضافة مجلد من الإعدادات." },
            { "Almost done", "أوشك على الانتهاء" },
            { "Starting in {0}", "يبدأ خلال {0}" },
            { "Time left {0}", "الوقت المتبقي {0}" },
            { "Your games are ready", "ألعابك جاهزة" },
            { "{0} of {1} games are ready", "الألعاب الجاهزة: {0} من {1}" },
            { "Covers {0}   \u00B7   Backgrounds {1}   \u00B7   Music {2}", "الأغلفة {0}   \u00B7   الخلفيات {1}   \u00B7   الموسيقى {2}" },
            { "Continue now", "المتابعة الآن" },
            { "Start playing", "ابدأ اللعب" },
            { "Fix this game", "تصحيح هذه اللعبة" },
            { "What is this game called?", "ما اسم هذه اللعبة؟" },
            { "Which game is it?", "أي لعبة هي؟" },
            { "The name, cover, background and music all change to it.", "سيتغير الاسم والغلاف والخلفية والموسيقى إليها." },
            { "Type another name", "كتابة اسم آخر" },
            { "Only the name: {0}", "الاسم فقط: {0}" },
            { "Getting the pictures and music of {0}", "جارٍ جلب صور وموسيقى {0}" },
            { "Find everything missing", "البحث عن كل ما ينقص" },
            { "Covers, backgrounds and music for games that have none yet.", "أغلفة وخلفيات وموسيقى للألعاب التي تنقصها." },
            { "{0} left", "المتبقي: {0}" },
            { "Finding things online is turned off in Settings.", "البحث عبر الإنترنت متوقف في الإعدادات." },
            { "Still looking. {0} left", "البحث مستمر. المتبقي: {0}" },
            { "Nothing is missing. Every game has all it needs.", "لا شيء ينقص. كل لعبة لديها ما تحتاجه." },
            { "Looking for what is missing. Games: {0}", "جارٍ البحث عما ينقص الألعاب. العدد: {0}" },
            { "Everything was found.", "عُثر على كل شيء." },
            { "Done. Complete now: {0}. Still missing something: {1}. Try Fix this game in the options of a game.", "انتهى البحث. اكتملت {0}، وما زال ينقص {1}. جرّب «تصحيح هذه اللعبة» من خيارات اللعبة." },

            // Messages
            { "That video can't be played here. MP4 works best.", "لا يمكن تشغيل هذا الفيديو هنا. صيغة MP4 هي الأفضل." },
            { "Searching for {0}", "جارٍ البحث عن {0}" },
            { "The search did not work. Check your connection.", "لم ينجح البحث. تحقق من الاتصال." },
            { "Nothing found for {0}", "لا توجد نتائج لـ {0}" },
            { "Playing the theme's song", "تعمل أغنية السمة الآن" },
            { "{0} added to favorites", "أضيفت إلى المفضلة: {0}" },
            { "{0} removed from favorites", "أزيلت من المفضلة: {0}" },
            { "Scanning your games", "جارٍ فحص ألعابك" },
            { "Scanning {0}", "جارٍ فحص {0}" },
            { "1 new item in your library", "عنصر جديد واحد في مكتبتك" },
            { "{0} new items in your library", "عناصر جديدة في مكتبتك: {0}" },
            { "That picture could not be used.", "تعذّر استخدام هذه الصورة." },
            { "That page could not be opened.", "تعذّر فتح هذه الصفحة." },
            { "{0} is hidden. Find it under Hidden in the library.", "أخفيت {0}. تجدها تحت «مخفي» في المكتبة." },
            { "That picture could not be copied.", "تعذّر نسخ هذه الصورة." },
            { "Can't add {0}. For disc images, add their folder.", "تعذّرت إضافة {0}. لصور الأقراص، أضف المجلد الذي يحتويها." },
            { "{0} is already in your library.", "{0} موجودة في مكتبتك بالفعل." },
            { "That file could not be added.", "تعذّرت إضافة هذا الملف." },
            { "Searching {0}", "جارٍ البحث في {0}" },
            { "No folders have been added.", "لم تُضف أي مجلدات." },
            { "That folder could not be opened.", "تعذّر فتح هذا المجلد." },
            { "The game's window can't be reached yet.", "لا يمكن الوصول إلى نافذة اللعبة بعد." },
            { "Opening {0}", "جارٍ فتح {0}" },
            { "Can't start {0}", "تعذّر تشغيل {0}" },
            { "{0} did not start, or closed right away.", "لم تعمل {0}، أو أغلقت فورًا." },
            { "You played {0} for {1}", "انتهت جلسة {0}. المدة: {1}" },
            { "Closing {0}", "جارٍ إغلاق {0}" },
            { "{0} is still running. Close it first.", "{0} ما زالت تعمل. أغلقها أولًا." },
            { "Start was cancelled.", "ألغي التشغيل." },
            { "Windows could not start it: {0}", "لم يتمكن Windows من تشغيلها: {0}" },
            { "The file is missing: {0}", "الملف غير موجود: {0}" },
            { "No emulator for {0} was found on this PC.", "لم يُعثر على محاكٍ لـ {0} على هذا الجهاز." },
            { "G-Port ran into a problem and has to close.\n\n{0}\n\nDetails are in data\\log.txt.", "واجه G-Port مشكلة ويجب إغلاقه.\n\n{0}\n\nالتفاصيل في الملف \u200Edata\\log.txt\u200E." }
        };
    }
}
