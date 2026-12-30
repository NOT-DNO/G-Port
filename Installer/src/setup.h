// The work itself: unpacks G-Port from this program onto the PC. Runs beside the drawing and never makes it wait.
#pragma once
#include "lang.h"
#include <bcrypt.h>
#include <compressapi.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <tlhelp32.h>
#include <string>
#include <vector>
#include <thread>
#include <mutex>
#include <atomic>
#include <condition_variable>
#include <cstring>

// G-Port is small and would be installed before the first picture changes, so files are written at a pace that
// lasts this long: enough to see all ten games. "Install at full speed" turns the pace off. Speed and time left are always the real ones.
const double SHOW_SECONDS = 45;

inline double now() { static LARGE_INTEGER f = [] { LARGE_INTEGER q; QueryPerformanceFrequency(&q); return q; }(); LARGE_INTEGER c; QueryPerformanceCounter(&c); return (double)c.QuadPart / f.QuadPart; }
inline std::wstring wide(const char* s, int n) { std::wstring w(MultiByteToWideChar(CP_UTF8, 0, s, n, nullptr, 0), 0); MultiByteToWideChar(CP_UTF8, 0, s, n, &w[0], (int)w.size()); return w; }
inline std::wstring folder(REFKNOWNFOLDERID id) { PWSTR p = nullptr; std::wstring r; if (SUCCEEDED(SHGetKnownFolderPath(id, KF_FLAG_CREATE, nullptr, &p))) r = p; CoTaskMemFree(p); return r; }
inline bool exists(const std::wstring& p) { return GetFileAttributesW(p.c_str()) != INVALID_FILE_ATTRIBUTES; }

const uint64_t BLOCK = 4 << 20; // files are packed in pieces of this size, so unpacking needs little memory
struct Packed { std::wstring name; uint64_t size, room; const BYTE *sha, *data; bool split; };
struct Payload
{
    std::vector<Packed> files; uint64_t total = 0;
    bool open()
    {
        HRSRC r = FindResourceW(nullptr, L"PACK", RT_RCDATA); if (!r) return false;
        const BYTE* p = (const BYTE*)LockResource(LoadResource(nullptr, r)); const BYTE* end = p + SizeofResource(nullptr, r);
        if (!p || end - p < 8 || memcmp(p, "GPK2", 4)) return false;
        uint32_t n; memcpy(&n, p + 4, 4); p += 8;
        for (uint32_t i = 0; i < n; i++)
        {
            if (end - p < 2) return false;
            uint16_t l; memcpy(&l, p, 2); if (end - p < 2 + l + 49) return false;
            Packed f; f.name = wide((const char*)p + 2, l); p += 2 + l; memcpy(&f.size, p, 8); memcpy(&f.room, p + 8, 8); f.split = p[16] != 0; f.sha = p + 17; p += 49; files.push_back(f); total += f.size;
        }
        for (Packed& f : files) { if ((uint64_t)(end - p) < f.room) return false; f.data = p; p += f.room; }
        return n > 0;
    }
};

// Gives back a file piece by piece. In a split piece the even bytes come first and then the odd ones: numbers of two bytes pack much smaller that way.
struct Unpacker
{
    DECOMPRESSOR_HANDLE h = nullptr; std::vector<BYTE> raw, mixed; const BYTE *p = nullptr, *end = nullptr;
    Unpacker() { CreateDecompressor(COMPRESS_ALGORITHM_LZMS, nullptr, &h); }
    ~Unpacker() { if (h) CloseDecompressor(h); }
    void open(const Packed& f) { p = f.data; end = p + f.room; }
    const BYTE* next(size_t n, bool split) // null: the file is damaged
    {
        uint32_t c; if (!h || end - p < 4) return nullptr; memcpy(&c, p, 4); p += 4; if ((uint64_t)(end - p) < c) return nullptr;
        raw.resize(BLOCK); SIZE_T got = 0; if (!Decompress(h, (PVOID)p, c, raw.data(), n, &got) || got != n) return nullptr; p += c;
        if (!split) return raw.data();
        mixed.resize(BLOCK); size_t half = n / 2; for (size_t i = 0; i < half; i++) { mixed[i * 2] = raw[i]; mixed[i * 2 + 1] = raw[half + i]; } if (n & 1) mixed[n - 1] = raw[n - 1];
        return mixed.data();
    }
};

struct Sha
{
    BCRYPT_ALG_HANDLE a = nullptr; BCRYPT_HASH_HANDLE h = nullptr;
    Sha() { BCryptOpenAlgorithmProvider(&a, BCRYPT_SHA256_ALGORITHM, nullptr, 0); BCryptCreateHash(a, &h, nullptr, 0, nullptr, 0, 0); }
    ~Sha() { if (h) BCryptDestroyHash(h); if (a) BCryptCloseAlgorithmProvider(a, 0); }
    void add(const BYTE* d, ULONG n) { BCryptHashData(h, (PUCHAR)d, n, 0); }
    bool same(const std::wstring& path, uint64_t size, const BYTE* want, const std::atomic<bool>& stop) // is this file there already?
    {
        HANDLE f = CreateFileW(path.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, nullptr); if (f == INVALID_HANDLE_VALUE) return false;
        LARGE_INTEGER z; bool ok = GetFileSizeEx(f, &z) && (uint64_t)z.QuadPart == size; std::vector<BYTE> b(1 << 20); DWORD n = 0; uint64_t all = 0;
        while (ok && !stop && ReadFile(f, b.data(), (DWORD)b.size(), &n, nullptr) && n) { add(b.data(), n); all += n; }
        CloseHandle(f); return ok && all == size && is(want);
    }
    bool is(const BYTE* want) { BYTE o[32]; return BCRYPT_SUCCESS(BCryptFinishHash(h, o, 32, 0)) && !memcmp(o, want, 32); }
};

// Below, equal or above zero, as "3.9.9" and "3.9.26" compare
inline int compareVersions(const std::wstring& a, const std::wstring& b)
{
    const wchar_t *p = a.c_str(), *q = b.c_str();
    while (*p || *q) { wchar_t *e, *f; long x = wcstol(p, &e, 10), y = wcstol(q, &f, 10); if (x != y) return x < y ? -1 : 1; if ((e == p && f == q)) return 0; p = *e == L'.' ? e + 1 : e; q = *f == L'.' ? f + 1 : f; }
    return 0;
}

struct Setup
{
    enum State { IDLE, RUNNING, DONE, FAILED, STOPPED };
    Payload pack;
    std::wstring dir, startMenu, desktop, regKey = L"Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\G-Port";
    std::string colour; // what the user picked, or nothing
    bool wantDesktop = true;
    std::wstring old; bool update = false; // the version that is here already; update: it is older than this one, so only what changed is replaced and every choice stays
    std::atomic<uint64_t> total{ 0 }; // bytes to write
    std::atomic<int> state{ IDLE }; std::atomic<uint64_t> done{ 0 }; std::atomic<bool> paused{ false }, fast{ false }, stop{ false };
    std::wstring error; // read only once state is FAILED

    ~Setup() { cancel(); if (work.joinable()) work.join(); }
    void begin()
    {
        if (work.joinable()) work.join();
        done = 0; paused = false; stop = false; error.clear(); total = pack.total; if (update) fast = true; state = RUNNING; work = std::thread([this] { run(); });
    }
    void pause(bool p) { { std::lock_guard<std::mutex> g(lock); paused = p; } wake.notify_all(); }
    void hurry() { { std::lock_guard<std::mutex> g(lock); fast = true; } wake.notify_all(); }
    void cancel() { { std::lock_guard<std::mutex> g(lock); stop = true; } wake.notify_all(); }

private:
    std::thread work; std::mutex lock; std::condition_variable wake;
    struct Problem { std::wstring text; };

    static std::wstring why(DWORD e)
    {
        if (e == ERROR_DISK_FULL || e == ERROR_HANDLE_DISK_FULL) return T(L"There is not enough free space on this drive.");
        if (e == ERROR_ACCESS_DENIED) return T(L"Windows does not allow writing to this folder. Choose another one.");
        if (e == ERROR_SHARING_VIOLATION || e == ERROR_LOCK_VIOLATION) return T(L"G-Port is open. Close it, then try again.");
        if (e == ERROR_WRITE_PROTECT) return T(L"This drive is write-protected. Choose another one.");
        wchar_t b[64]; swprintf(b, 64, T(L"Windows reported error %lu."), e); return b;
    }
    // Every running program that is the G-Port.exe of this folder
    std::vector<DWORD> open()
    {
        std::vector<DWORD> r; HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); if (s == INVALID_HANDLE_VALUE) return r;
        PROCESSENTRY32W e = { sizeof e }; std::wstring want = dir + L"\\G-Port.exe";
        for (BOOL ok = Process32FirstW(s, &e); ok; ok = Process32NextW(s, &e))
        {
            if (lstrcmpiW(e.szExeFile, L"G-Port.exe")) continue;
            HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, e.th32ProcessID); if (!p) continue;
            wchar_t n[1024]; DWORD z = 1024; if (QueryFullProcessImageNameW(p, 0, n, &z) && !lstrcmpiW(n, want.c_str())) r.push_back(e.th32ProcessID); CloseHandle(p);
        }
        CloseHandle(s); return r;
    }
    // Asks an open G-Port to close, as its own X would, so it saves everything first. It is never forced: if it stays, the update says so and changes nothing.
    void closeOpen()
    {
        bool asked = false;
        for (double end = now() + 15; now() < end && !stop; Sleep(100))
        {
            std::vector<DWORD> ids = open(); if (ids.empty()) { if (asked) Sleep(200); return; }
            if (asked) continue;
            asked = true;
            EnumWindows([](HWND w, LPARAM p) -> BOOL { DWORD id = 0; GetWindowThreadProcessId(w, &id); for (DWORD x : *(std::vector<DWORD>*)p) if (x == id && IsWindowVisible(w) && !GetWindow(w, GW_OWNER)) PostMessageW(w, WM_CLOSE, 0, 0); return TRUE; }, (LPARAM)&ids);
        }
    }
    static void folders(const std::wstring& p)
    {
        int e = SHCreateDirectoryExW(nullptr, p.c_str(), nullptr);
        if (e != ERROR_SUCCESS && e != ERROR_ALREADY_EXISTS && e != ERROR_FILE_EXISTS) throw Problem{ why(e) };
    }
    void link(const std::wstring& at, const std::wstring& exe)
    {
        IShellLinkW* s = nullptr; IPersistFile* f = nullptr;
        if (SUCCEEDED(CoCreateInstance(CLSID_ShellLink, nullptr, CLSCTX_INPROC_SERVER, IID_IShellLinkW, (void**)&s)))
        {
            s->SetPath(exe.c_str()); s->SetWorkingDirectory(dir.c_str()); s->SetDescription(T(L"All your games in one place"));
            if (SUCCEEDED(s->QueryInterface(IID_IPersistFile, (void**)&f))) { f->Save(at.c_str(), TRUE); f->Release(); }
            s->Release();
        }
    }
    void record()
    {
        HKEY k; if (RegCreateKeyExW(HKEY_CURRENT_USER, regKey.c_str(), 0, nullptr, 0, KEY_WRITE, nullptr, &k, nullptr)) return;
        auto text = [&](const wchar_t* n, const std::wstring& v) { RegSetValueExW(k, n, 0, REG_SZ, (const BYTE*)v.c_str(), (DWORD)(v.size() + 1) * 2); };
        auto num = [&](const wchar_t* n, DWORD v) { RegSetValueExW(k, n, 0, REG_DWORD, (const BYTE*)&v, 4); };
        text(L"DisplayName", L"G-Port"); text(L"DisplayVersion", GPORT_VERSION); text(L"Publisher", L"G-Port"); text(L"DisplayIcon", dir + L"\\G-Port.exe"); text(L"InstallLocation", dir);
        text(L"UninstallString", L"\"" + dir + L"\\Uninstall.exe\""); num(L"EstimatedSize", (DWORD)(pack.total / 1024)); num(L"NoModify", 1); num(L"NoRepair", 1);
        RegCloseKey(k);
    }
    void run()
    {
        SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_BELOW_NORMAL);
        HRESULT co = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
        std::vector<std::wstring> parts; std::vector<const Packed*> todo; // the files to write
        HANDLE h = INVALID_HANDLE_VALUE;
        int end = DONE;
        try
        {
            folders(dir);
            uint64_t need = 0; for (const Packed& f : pack.files) { Sha s; if (update && s.same(dir + L"\\" + f.name, f.size, f.sha, stop)) continue; todo.push_back(&f); need += f.size; }
            total = std::max<uint64_t>(need, 1); if (!need) done = 1;
            ULARGE_INTEGER room; if (GetDiskFreeSpaceExW(dir.c_str(), &room, nullptr, nullptr) && room.QuadPart < total + (20 << 20)) throw Problem{ why(ERROR_DISK_FULL) };
            double worked = 0, last = now(); Unpacker unpack; // worked: time spent working, without pauses
            for (const Packed* one : todo)
            {
                const Packed& f = *one;
                std::wstring to = dir + L"\\" + f.name, part = to + L".part"; folders(to.substr(0, to.find_last_of(L'\\')));
                h = CreateFileW(part.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr); if (h == INVALID_HANDLE_VALUE) throw Problem{ why(GetLastError()) };
                parts.push_back(part);
                Sha sha; unpack.open(f); const BYTE* piece = nullptr;
                for (uint64_t at = 0; at < f.size;)
                {
                    {
                        std::unique_lock<std::mutex> g(lock);
                        for (;;)
                        {
                            if (stop) { end = STOPPED; break; }
                            double t = now(); if (!paused) worked += t - last; last = t;
                            if (paused) { wake.wait(g); last = now(); continue; }
                            double due = fast ? 0 : (double)done / total * SHOW_SECONDS - worked;
                            if (due <= 0) break;
                            wake.wait_for(g, std::chrono::microseconds((long long)(due * 1e6) + 200));
                        }
                    }
                    if (end == STOPPED) break;
                    DWORD n = (DWORD)std::min<uint64_t>(f.size - at, 32768), w = 0; uint64_t in = at % BLOCK;
                    if (!in && !(piece = unpack.next((size_t)std::min(f.size - at, BLOCK), f.split))) throw Problem{ T(L"This setup file is damaged. Get a new copy of it.") };
                    if (!WriteFile(h, piece + in, n, &w, nullptr) || w != n) throw Problem{ why(GetLastError()) };
                    sha.add(piece + in, n); at += n; done += n;
                    if (fast) worked = (double)done / total * SHOW_SECONDS;
                }
                CloseHandle(h); h = INVALID_HANDLE_VALUE;
                if (end == STOPPED) break;
                if (!sha.is(f.sha)) throw Problem{ T(L"This setup file is damaged. Get a new copy of it.") };
            }
            if (end == DONE)
            {
                // Everything is there: now the new files take the place of the old ones. G-Port.exe is first, so an open G-Port stops it before anything changes.
                if (update) closeOpen();
                for (size_t i = 0; i < todo.size(); i++)
                    if (!MoveFileExW(parts[i].c_str(), (dir + L"\\" + todo[i]->name).c_str(), MOVEFILE_REPLACE_EXISTING))
                    {
                        DWORD e = GetLastError(); throw Problem{ e == ERROR_ACCESS_DENIED && exists(dir + L"\\" + todo[i]->name) ? why(ERROR_SHARING_VIOLATION) : why(e) };
                    }
                parts.clear();
                link(startMenu + L"\\G-Port.lnk", dir + L"\\G-Port.exe"); if (wantDesktop) link(desktop + L"\\G-Port.lnk", dir + L"\\G-Port.exe");
                // Songs that older versions had and this one does not
                if (update) for (const wchar_t* n : { L"Garage", L"Neon Harbor", L"Power On", L"Save Point", L"The Gate", L"Many Worlds", L"Slow Orbit", L"Memory Card", L"Lantern Road" }) DeleteFileW((dir + L"\\music\\" + n + L".m4a").c_str());
                // Shizuka Night went out in 4.1.1
                if (update) for (const wchar_t* n : { L"\\themes\\Shizuka Night\\sounds", L"\\themes\\Shizuka Night", L"\\themes" })
                {
                    std::wstring d = dir + n; WIN32_FIND_DATAW x; HANDLE f = lstrcmpW(n, L"\\themes") ? FindFirstFileW((d + L"\\*").c_str(), &x) : INVALID_HANDLE_VALUE;
                    if (f != INVALID_HANDLE_VALUE) { do if (!(x.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)) DeleteFileW((d + L"\\" + x.cFileName).c_str()); while (FindNextFileW(f, &x)); FindClose(f); }
                    RemoveDirectoryW(d.c_str());
                }
                record(); if (!update) saveChoices(dir, colour); // the launcher opens in the language and colour chosen here
                SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, nullptr, nullptr);
            }
        }
        catch (const Problem& p) { error = p.text; end = FAILED; }
        if (h != INVALID_HANDLE_VALUE) CloseHandle(h);
        for (const std::wstring& p : parts) DeleteFileW(p.c_str());
        if (end != DONE) { RemoveDirectoryW((dir + L"\\model").c_str()); RemoveDirectoryW((dir + L"\\music").c_str()); RemoveDirectoryW((dir + L"\\themes\\Shizuka Night\\sounds").c_str()); RemoveDirectoryW((dir + L"\\themes\\Shizuka Night").c_str()); RemoveDirectoryW((dir + L"\\themes").c_str()); RemoveDirectoryW(dir.c_str()); } // only goes if empty
        if (SUCCEEDED(co)) CoUninitialize();
        state = end;
    }
};
