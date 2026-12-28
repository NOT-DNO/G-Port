// The installer's words. The English text is the key, as in the launcher's Lang.cs; a text without a line here shows in English.
#pragma once
#include <windows.h>
#include <shlobj.h>
#include <atomic>
#include <string>
#include <cwchar>

inline std::atomic<bool> arabic{ false };
inline std::atomic<const wchar_t*> untranslated{ nullptr }; // for the self-test

inline const wchar_t* T(const wchar_t* en)
{
    static const wchar_t* const WORDS[][2] = {
        { L"All your games in one place", L"كل ألعابك في مكان واحد" },
        { L"Get started", L"ابدأ الآن" },
        { L"Change", L"تغيير" },
        { L"Desktop shortcut", L"اختصار على سطح المكتب" },
        { L"Installing G-Port", L"جارٍ تثبيت G-Port" },
        { L"Paused", L"متوقف مؤقتًا" },
        { L"Finishing up", L"اللمسات الأخيرة" },
        { L"Getting ready", L"جارٍ التحضير" },
        { L"Install at full speed", L"تثبيت بأقصى سرعة" },
        { L"Pause", L"إيقاف مؤقت" },
        { L"Resume", L"متابعة" },
        { L"%.1f of %.1f MB", L"%.1f من \x200E%.1f MB\x200E" },
        { L"%.0f MB/s", L"\x200E%.0f MB/s\x200E" },
        { L"%.1f MB/s", L"\x200E%.1f MB/s\x200E" },
        { L"%d second left", L"بقيت ثانية واحدة" },
        { L"%d seconds left", L"بقيت %d ثانية" },
        { L"About %d minutes left", L"بقي حوالي %d دقيقة" },
        { L"G-Port is ready", L"أصبح G-Port جاهزًا" },
        { L"You'll find it on your desktop and in the Start menu", L"ستجده على سطح المكتب وفي قائمة ابدأ" },
        { L"You'll find it in the Start menu", L"ستجده في قائمة ابدأ" },
        { L"Launch now", L"تشغيل الآن" },
        { L"Close", L"إغلاق" },
        { L"G-Port was not installed", L"لم يتم تثبيت G-Port" },
        { L"Stop installing?", L"إيقاف التثبيت؟" },
        { L"The files copied so far will be removed.", L"ستُحذف الملفات التي نُسخت حتى الآن." },
        { L"Try again", L"إعادة المحاولة" },
        { L"Choose a folder", L"اختيار مجلد" },
        { L"Keep installing", L"متابعة التثبيت" },
        { L"Stop", L"إيقاف" },
        // over a version that is here already
        { L"An update is available", L"يتوفر تحديث" },
        { L"Update", L"تحديث" },
        { L"Not now", L"ليس الآن" },
        { L"Updating G-Port", L"جارٍ تحديث G-Port" },
        { L"G-Port is up to date", L"تم تحديث G-Port" },
        { L"Your games, settings, pictures and music stay as they are.", L"تبقى ألعابك والإعدادات والصور والموسيقى كما هي." },
        { L"G-Port was not updated", L"لم يتم تحديث G-Port" },
        { L"Stop updating?", L"إيقاف التحديث؟" },
        { L"The version you have now stays as it is.", L"تبقى النسخة الموجودة لديك كما هي." },
        { L"Keep updating", L"متابعة التحديث" },
        { L"G-Port %ls is already installed", L"G-Port %ls مثبّت بالفعل" },
        { L"Install again", L"التثبيت مرة أخرى" },
        // what G-Port does
        { L"Every game in one place", L"كل ألعابك في مكان واحد" },
        { L"Steam, Epic, GOG, Ubisoft, EA, Battle.net and Xbox games are found by themselves and shown together, covers and all.", L"يعثر G-Port تلقائيًا على ألعابك من Steam وEpic وGOG وUbisoft وEA وBattle.net وXbox، ويعرضها معًا بأغلفتها." },
        { L"Your consoles, too", L"وألعاب أجهزتك أيضًا" },
        { L"PlayStation, Nintendo, Xbox and Sega games start in the emulator you already have, straight from the same row.", L"ألعاب PlayStation وNintendo وXbox وSega تعمل في المحاكي الموجود لديك، ومن الصف نفسه مباشرة." },
        { L"Each game brings its music", L"لكل لعبة موسيقاها" },
        { L"Stop on a game and its own soundtrack fades in. Leave it and the music makes way for the next one.", L"توقف عند لعبة لتبدأ موسيقاها بهدوء. انتقل إلى غيرها فتفسح المجال لموسيقى اللعبة التالية." },
        { L"Pictures with depth", L"صور لها عمق" },
        { L"Turn a game's artwork into a slow, floating 3D scene, or let a short clip play behind it.", L"حوّل صورة اللعبة إلى مشهد ثلاثي الأبعاد يتحرك بهدوء، أو اعرض خلفها مقطعًا قصيرًا." },
        { L"Playtime and achievements", L"وقت اللعب والإنجازات" },
        { L"See how long you played, what you unlocked and what is left. No account or sign-in needed.", L"اعرف كم لعبت وما فتحته من إنجازات وما تبقى، بلا حساب ولا تسجيل دخول." },
        { L"Controller, mouse or keyboard", L"ذراع تحكم أو فأرة أو لوحة مفاتيح" },
        { L"Everything works with an Xbox or PlayStation controller, and the button hints follow what you hold.", L"كل شيء يعمل بذراع Xbox أو PlayStation، وتتغير رموز الأزرار حسب ما تستخدمه." },
        // problems
        { L"There is not enough free space on this drive.", L"لا توجد مساحة كافية على هذا القرص." },
        { L"Windows does not allow writing to this folder. Choose another one.", L"لا يسمح Windows بالكتابة في هذا المجلد. اختر مجلدًا آخر." },
        { L"G-Port is open. Close it, then try again.", L"G-Port مفتوح. أغلقه ثم حاول مرة أخرى." },
        { L"This drive is write-protected. Choose another one.", L"هذا القرص محمي من الكتابة. اختر قرصًا آخر." },
        { L"Windows reported error %lu.", L"أبلغ Windows عن الخطأ %lu." },
        { L"This setup file is damaged. Get a new copy of it.", L"ملف التثبيت هذا تالف. احصل على نسخة جديدة منه." },
        { L"G-Port could not be started. Open it from the Start menu.", L"تعذّر تشغيل G-Port. افتحه من قائمة ابدأ." },
        { L"This PC could not show the installer (%hs, 0x%08lX).\n\nUpdate the graphics driver and try again.", L"تعذّر عرض برنامج التثبيت على هذا الجهاز (%hs, 0x%08lX).\n\nحدّث برنامج تشغيل بطاقة الرسومات ثم حاول مرة أخرى." },
        { L"The graphics driver stopped working. Restart the PC and run the installer again.", L"توقف برنامج تشغيل بطاقة الرسومات عن العمل. أعد تشغيل الجهاز ثم شغّل برنامج التثبيت مرة أخرى." },
        { L"Choose where to install G-Port", L"اختر مكان تثبيت G-Port" },
        { L"Install here", L"تثبيت هنا" },
        // Uninstall.exe
        { L"Remove G-Port from this PC?", L"إزالة G-Port من هذا الجهاز؟" },
        { L"Do you also want to remove everything saved by G-Port: your library, playtime, settings, pictures and music? Your games are not touched.", L"هل تريد أيضًا إزالة كل ما حفظه G-Port: مكتبتك ووقت اللعب والإعدادات والصور والموسيقى؟ لن تتأثر ألعابك." },
        { L"Yes, remove everything\nNothing of G-Port stays on this PC. This can't be undone.", L"نعم، إزالة كل شيء\nلن يبقى أي شيء من G-Port على هذا الجهاز. لا يمكن التراجع عن ذلك." },
        { L"No, keep my data\nIf you install G-Port again, everything will be as you left it.", L"لا، الاحتفاظ ببياناتي\nإذا ثبّتَّ G-Port مرة أخرى فستجد كل شيء كما تركته." },
        { L"Cancel", L"إلغاء" },
        { L"G-Port is open. Close it, then choose Retry.", L"G-Port مفتوح. أغلقه ثم اختر إعادة المحاولة." },
        { L"G-Port and everything it saved were removed.", L"تمت إزالة G-Port وكل ما حفظه." },
        { L"G-Port was removed, but some of its files are in use and stayed here:\n\n%ls", L"تمت إزالة G-Port، لكن بعض ملفاته قيد الاستخدام وبقيت هنا:\n\n\x200E%ls\x200E" },
        { L"G-Port was removed. Your library and settings were kept.", L"تمت إزالة G-Port. بقيت مكتبتك وإعداداتك محفوظة." },
        { L"G-Port could not be removed. Restart the PC and try again.", L"تعذّرت إزالة G-Port. أعد تشغيل الجهاز ثم حاول مرة أخرى." },
    };
    if (!arabic) return en;
    for (auto& w : WORDS) if (!wcscmp(w[0], en)) return w[1];
    untranslated = en; return en;
}
// Arabic counts one, two, a few (3 to 10) and many differently
inline std::wstring secondsLeft(int n)
{
    if (arabic && n == 2) return L"بقيت ثانيتان";
    wchar_t b[64]; swprintf(b, 64, arabic && n % 100 >= 3 && n % 100 <= 10 ? L"بقيت %d ثوانٍ" : T(n == 1 ? L"%d second left" : L"%d seconds left"), n); return b;
}
inline std::wstring minutesLeft(int n)
{
    if (arabic && n == 2) return L"بقي حوالي دقيقتين";
    wchar_t b[64]; swprintf(b, 64, arabic && n % 100 >= 3 && n % 100 <= 10 ? L"بقي حوالي %d دقائق" : T(L"About %d minutes left"), n); return b;
}
// Keeps a path, or a number and its sign, together on an Arabic page
inline std::wstring ltr(const std::wstring& s) { return arabic ? L"\x200E" + s + L"\x200E" : s; }
inline UINT boxSide() { return arabic ? MB_RTLREADING | MB_RIGHT : 0; }

// Where the launcher keeps its data, whatever folder it is installed in; Paths in its src\App\Core.cs says the same. GPORT_DATA names another folder, for tests
inline std::wstring dataHome()
{
    wchar_t e[MAX_PATH]; DWORD n = GetEnvironmentVariableW(L"GPORT_DATA", e, MAX_PATH); if (n && n < MAX_PATH) return e;
    PWSTR p = nullptr; std::wstring r; if (SUCCEEDED(SHGetKnownFolderPath(FOLDERID_LocalAppData, 0, nullptr, &p))) r = std::wstring(p) + L"\\G-Port\\data"; CoTaskMemFree(p); return r;
}
inline bool hasData(const std::wstring& d) { for (auto f : { L"\\library.json", L"\\settings.json" }) if (GetFileAttributesW((d + f).c_str()) != INVALID_FILE_ATTRIBUTES) return true; return false; }
// Up to 3.4 it was kept beside the program. The launcher brings that over when it starts, so until then it is still the one that counts
inline std::wstring dataOf(const std::wstring& dir) { std::wstring home = dataHome(), old = dir + L"\\data"; return !hasData(home) && hasData(old) ? old : home; }

// The launcher keeps its language and colour in settings.json
inline std::string readFile(const std::wstring& p)
{
    std::string s; HANDLE h = CreateFileW(p.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, 0, nullptr); if (h == INVALID_HANDLE_VALUE) return s;
    DWORD n = GetFileSize(h, nullptr), got = 0; if (n < (1 << 20)) { s.resize(n); if (!ReadFile(h, &s[0], n, &got, nullptr)) got = 0; s.resize(got); } CloseHandle(h); return s;
}
inline std::string settingOf(const std::string& settings, const std::string& name)
{
    std::string key = "\"" + name + "\":\""; size_t a = settings.find(key); if (a == std::string::npos) return ""; a += key.size();
    size_t b = settings.find('"', a); return b == std::string::npos ? "" : settings.substr(a, b - a);
}
inline std::string languageOf(const std::string& settings) { return settingOf(settings, "Language"); } // "Arabic", "English" or nothing
inline bool putSetting(std::string& s, const std::string& name, const std::string& value)
{
    std::string key = "\"" + name + "\":\""; size_t a = s.find(key); if (s.empty()) s = "{}";
    if (a != std::string::npos) { a += key.size(); size_t b = s.find('"', a); if (b == std::string::npos) return false; s.replace(a, b - a, value); return true; }
    size_t o = s.find('{'), q = o == std::string::npos ? o : s.find_first_not_of(" \r\n\t", o + 1); if (q == std::string::npos) return false;
    s.insert(o + 1, key + value + (s[q] == '}' ? "\"" : "\",")); return true;
}
// Leaves everything else in the file as it is. False: it could not be written
inline bool saveChoices(const std::wstring& dir, const std::string& colour) // colour: empty if none was picked
{
    std::wstring d = dataOf(dir), f = d + L"\\settings.json", t = f + L".setup"; std::string s = readFile(f), want = arabic ? "Arabic" : "English"; if (s.empty()) s = readFile(f + L".bak");
    bool speak = languageOf(s) != want && (!s.empty() || arabic), paint = !colour.empty() && settingOf(s, "Color") != colour; if (!speak && !paint) return true; // English is what the launcher starts with
    if ((speak && !putSetting(s, "Language", want)) || (paint && !putSetting(s, "Color", colour))) return false;
    SHCreateDirectoryExW(nullptr, d.c_str(), nullptr); HANDLE h = CreateFileW(t.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, 0, nullptr); if (h == INVALID_HANDLE_VALUE) return false;
    DWORD n = 0; bool ok = WriteFile(h, s.data(), (DWORD)s.size(), &n, nullptr) && n == s.size(); CloseHandle(h);
    if (ok) ok = MoveFileExW(t.c_str(), f.c_str(), MOVEFILE_REPLACE_EXISTING); if (!ok) DeleteFileW(t.c_str()); return ok;
}
