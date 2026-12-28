// Uninstall.exe: removes what the installer put there, and all that G-Port saved if the user says so.
#include <windows.h>
#include <commctrl.h>
#include <shlobj.h>
#include <string>
#include "lang.h"

static const wchar_t* FILES[] = { L"G-Port.exe", L"model\\depth.onnx", L"model\\upscale.onnx", L"model\\NOTICE.txt", L"README.md", L"Uninstall.exe",
    L"music\\Above the Clouds.m4a", L"music\\First Light.m4a", L"music\\Garage.m4a", L"music\\Glass Window.m4a", L"music\\Home Screen.m4a", L"music\\Lantern Road.m4a", L"music\\Many Worlds.m4a", L"music\\Memory Card.m4a", L"music\\Neon Harbor.m4a", L"music\\Power On.m4a", L"music\\Save Point.m4a", L"music\\Silver Wave.m4a", L"music\\Slow Orbit.m4a", L"music\\The Gate.m4a" };
static const wchar_t* KEY = L"Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\G-Port";

static const wchar_t* RUN = L"Software\\Microsoft\\Windows\\CurrentVersion\\Run";
static std::wstring entry(const wchar_t* key, const wchar_t* name) { wchar_t v[1024]; DWORD z = sizeof v; return RegGetValueW(HKEY_CURRENT_USER, key, name, RRF_RT_REG_SZ, nullptr, v, &z) ? L"" : v; }

static bool there(const std::wstring& p) { return GetFileAttributesW(p.c_str()) != INVALID_FILE_ATTRIBUTES; }
static std::wstring known(REFKNOWNFOLDERID id) { PWSTR p = nullptr; std::wstring r; if (SUCCEEDED(SHGetKnownFolderPath(id, 0, nullptr, &p))) r = p; CoTaskMemFree(p); return r; }
static void wipe(const std::wstring& d) // a folder with all in it; links are removed, not followed
{
    WIN32_FIND_DATAW f; HANDLE h = FindFirstFileW((d + L"\\*").c_str(), &f); if (h == INVALID_HANDLE_VALUE) return;
    do
    {
        std::wstring n = f.cFileName, p = d + L"\\" + n; if (n == L"." || n == L"..") continue;
        if (f.dwFileAttributes & FILE_ATTRIBUTE_READONLY) SetFileAttributesW(p.c_str(), FILE_ATTRIBUTE_NORMAL);
        if (!(f.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)) DeleteFileW(p.c_str());
        else if (f.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) RemoveDirectoryW(p.c_str());
        else wipe(p);
    } while (FindNextFileW(h, &f));
    FindClose(h); RemoveDirectoryW(d.c_str());
}
// A shortcut is only removed when it leads to this copy
static void unlink(const std::wstring& at, const std::wstring& exe)
{
    IShellLinkW* s = nullptr; IPersistFile* f = nullptr; bool mine = false;
    if (SUCCEEDED(CoCreateInstance(CLSID_ShellLink, nullptr, CLSCTX_INPROC_SERVER, IID_IShellLinkW, (void**)&s)))
    {
        if (SUCCEEDED(s->QueryInterface(IID_IPersistFile, (void**)&f)))
        {
            wchar_t p[MAX_PATH] = L""; if (SUCCEEDED(f->Load(at.c_str(), STGM_READ)) && SUCCEEDED(s->GetPath(p, MAX_PATH, nullptr, SLGP_RAWPATH))) mine = !lstrcmpiW(p, exe.c_str());
            f->Release();
        }
        s->Release();
    }
    if (mine) DeleteFileW(at.c_str());
}

// This copy in the temporary folder can't delete itself while it runs, so Windows' command line does it two seconds later
static void tidy(const std::wstring& copy)
{
    wchar_t sys[MAX_PATH]; GetSystemDirectoryW(sys, MAX_PATH); std::wstring cmd = std::wstring(L"\"") + sys + L"\\cmd.exe\" /d /c \"ping -n 3 127.0.0.1 >nul & del \"" + copy + L"\"\"";
    STARTUPINFOW si = { sizeof si }; PROCESS_INFORMATION pi;
    if (CreateProcessW((std::wstring(sys) + L"\\cmd.exe").c_str(), &cmd[0], nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, sys, &si, &pi)) { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
}

// Uninstall.exe                       asks, then starts a copy of itself from the temporary folder, as a running program can't delete itself
// Uninstall.exe --remove folder pid data|keep [test]
int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    int n; PWSTR* a = CommandLineToArgvW(GetCommandLineW(), &n);
    wchar_t me[MAX_PATH]; GetModuleFileNameW(nullptr, me, MAX_PATH);
    if (n >= 5 && !lstrcmpW(a[1], L"--remove"))
    {
        std::wstring d = a[2]; arabic = languageOf(readFile(dataOf(d) + L"\\settings.json")) == "Arabic"; bool data = !lstrcmpW(a[4], L"data"), test = n > 5;
        if (HANDLE p = OpenProcess(SYNCHRONIZE, FALSE, _wtoi(a[3]))) { WaitForSingleObject(p, 15000); CloseHandle(p); }
        if (!there(d + L"\\G-Port.exe") || !there(d + L"\\Uninstall.exe")) return 1; // not a G-Port folder
        while (!DeleteFileW((d + L"\\G-Port.exe").c_str()) && there(d + L"\\G-Port.exe"))
            if (test || MessageBoxW(nullptr, T(L"G-Port is open. Close it, then choose Retry."), L"G-Port", MB_RETRYCANCEL | MB_SETFOREGROUND | boxSide()) != IDRETRY) return 1;
        for (auto f : FILES) DeleteFileW((d + L"\\" + f).c_str());
        { WIN32_FIND_DATAW x; HANDLE h = FindFirstFileW((d + L"\\exclusive\\*.gpx").c_str(), &x); if (h != INVALID_HANDLE_VALUE) { do DeleteFileW((d + L"\\exclusive\\" + x.cFileName).c_str()); while (FindNextFileW(h, &x)); FindClose(h); } RemoveDirectoryW((d + L"\\exclusive").c_str()); } // locked themes of versions before 4
        wipe(d + L"\\themes\\Shizuka Night"); RemoveDirectoryW((d + L"\\themes").c_str());
    RemoveDirectoryW((d + L"\\model").c_str()); RemoveDirectoryW((d + L"\\music").c_str());
        if (data) { std::wstring home = dataHome(); wipe(d + L"\\data"); if (!home.empty()) { wipe(home); RemoveDirectoryW(home.substr(0, home.find_last_of(L'\\')).c_str()); } }
        RemoveDirectoryW(d.c_str()); // stays only if something else is in it
        if (!test)
        {
            unlink(known(FOLDERID_Programs) + L"\\G-Port.lnk", d + L"\\G-Port.exe"); unlink(known(FOLDERID_Desktop) + L"\\G-Port.lnk", d + L"\\G-Port.exe");
            // Only what belongs to this copy: there may be another one
            if (!lstrcmpiW(entry(KEY, L"InstallLocation").c_str(), d.c_str())) { RegDeleteTreeW(HKEY_CURRENT_USER, KEY); RegDeleteKeyW(HKEY_CURRENT_USER, KEY); }
            if (!lstrcmpiW(entry(RUN, L"G-Port").c_str(), (L"\"" + d + L"\\G-Port.exe\"").c_str())) RegDeleteKeyValueW(HKEY_CURRENT_USER, RUN, L"G-Port"); // "Start with Windows"
            SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, nullptr, nullptr);
            std::wstring left = !data ? L"" : there(dataHome()) ? dataHome() : there(d + L"\\data") ? d + L"\\data" : L""; wchar_t z[1024];
            swprintf(z, 1024, T(!data ? L"G-Port was removed. Your library and settings were kept." : left.empty() ? L"G-Port and everything it saved were removed." : L"G-Port was removed, but some of its files are in use and stayed here:\n\n%ls"), left.c_str());
            MessageBoxW(nullptr, z, L"G-Port", MB_SETFOREGROUND | boxSide());
            tidy(me);
        }
        return 0;
    }
    std::wstring dir = me; dir.resize(dir.find_last_of(L'\\')); arabic = languageOf(readFile(dataOf(dir) + L"\\settings.json")) == "Arabic";
    TASKDIALOGCONFIG c = { sizeof c }; int hit = 0;
    TASKDIALOG_BUTTON b[] = { { 100, T(L"Yes, remove everything\nNothing of G-Port stays on this PC. This can't be undone.") }, { 101, T(L"No, keep my data\nIf you install G-Port again, everything will be as you left it.") }, { IDCANCEL, T(L"Cancel") } };
    c.dwFlags = TDF_ALLOW_DIALOG_CANCELLATION | TDF_USE_HICON_MAIN | TDF_USE_COMMAND_LINKS; c.pszWindowTitle = L"G-Port"; c.hMainIcon = LoadIconW(GetModuleHandleW(nullptr), MAKEINTRESOURCEW(1));
    c.pszMainInstruction = T(L"Remove G-Port from this PC?"); c.pszContent = T(L"Do you also want to remove everything saved by G-Port: your library, playtime, settings, pictures and music? Your games are not touched.");
    c.pButtons = b; c.cButtons = 3; if (arabic) c.dwFlags |= TDF_RTL_LAYOUT; c.nDefaultButton = IDCANCEL;
    if (FAILED(TaskDialogIndirect(&c, &hit, nullptr, nullptr)) || (hit != 100 && hit != 101)) return 0;
    bool data = hit == 100;
    wchar_t t[MAX_PATH]; GetTempPathW(MAX_PATH, t); std::wstring copy = std::wstring(t) + L"G-Port-uninstall.exe";
    if (!CopyFileW(me, copy.c_str(), FALSE)) { MessageBoxW(nullptr, T(L"G-Port could not be removed. Restart the PC and try again."), L"G-Port", MB_ICONERROR | boxSide()); return 1; }
    std::wstring cmd = L"\"" + copy + L"\" --remove \"" + dir + L"\" " + std::to_wstring(GetCurrentProcessId()) + (data ? L" data" : L" keep");
    STARTUPINFOW si = { sizeof si }; PROCESS_INFORMATION pi;
    if (CreateProcessW(copy.c_str(), &cmd[0], nullptr, nullptr, FALSE, 0, nullptr, t, &si, &pi)) { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
    return 0;
}
