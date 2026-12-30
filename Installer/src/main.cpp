// G-Port setup. The window lives on one thread, drawing on another and the install on a third, so none waits for another.
#include "lang.h"
#include "gfx.h"
#include "live.h"
#include "pictures.h"
#include "setup.h"
#include <windowsx.h>
#include <dwmapi.h>
#include <shellapi.h>
#include <mmsystem.h>

const float LW = 1280, LH = 720; // all layout is in these units
enum { MSG_SHOW = WM_APP + 1, MSG_FOLDER, MSG_END, MSG_FAIL };

struct Event { enum Kind { DOWN, UP, KEY, CLOSE, FOLDER } kind; float x, y; int key; std::wstring text; };
struct Shared
{
    HWND wnd = nullptr, big = nullptr; float S = 1; // S: pixels to one layout unit
    std::mutex lock; std::vector<Event> events; std::vector<RECT> hot; std::wstring fail;
    std::atomic<int> mx{ -999 }, my{ -999 }; std::atomic<bool> quit{ false }, hand{ false };
    void send(Event e) { std::lock_guard<std::mutex> g(lock); events.push_back(std::move(e)); }
} sh;
struct Options { bool test = false, shots = false, fast = false, stop = false, bare = false; double every = 1.7; std::wstring dir, look, lang; bool turn = false, nocard = false, quiet = false; std::string colour; } opt;

struct Feature { const wchar_t *icon, *title, *text; };
const Feature FEATURES[] = {
    { L"\xE8F1", L"Every game in one place", L"Steam, Epic, GOG, Ubisoft, EA, Battle.net and Xbox games are found by themselves and shown together, covers and all." },
    { L"\xE7FC", L"Your consoles, too", L"PlayStation, Nintendo, Xbox and Sega games start in the emulator you already have, straight from the same row." },
    { L"\xE8D6", L"Each game brings its music", L"Stop on a game and its own soundtrack fades in. Leave it and the music makes way for the next one." },
    { L"\xE8B9", L"Pictures with depth", L"Turn a game's artwork into a slow, floating 3D scene, or let a short clip play behind it." },
    { L"\xE73E", L"Playtime and achievements", L"See how long you played, what you unlocked and what is left. No account or sign-in needed." },
    { L"\xE765", L"Controller, mouse or keyboard", L"Everything works with an Xbox or PlayStation controller, and the button hints follow what you hold." },
};
const int FEATURE_COUNT = sizeof FEATURES / sizeof *FEATURES; const float FEATURE_SECONDS = SHOW_SECONDS / FEATURE_COUNT; // each is shown once

inline float ease(float t) { t = clamp01(t); return t < 0.5f ? 4 * t * t * t : 1 - powf(-2 * t + 2, 3) / 2; }
inline float out(float t) { t = clamp01(t); return 1 - powf(1 - t, 3); }
inline float span(float t, float a, float b) { return clamp01((t - a) / (b - a)); }

// ---------------------------------------------------------------- flat drawing: text, buttons, the loading bar
struct Pen
{
    Gfx& g; float S; Com<ID2D1SolidColorBrush> ink; Com<ID2D1LinearGradientBrush> shine; Com<ID2D1RadialGradientBrush> glow, bead;
    Com<ID2D1PathGeometry> ringBack, ringFront; Com<ID2D1StrokeStyle> round; std::map<std::wstring, Com<IDWriteTextLayout>> cache; const wchar_t* face = L"Bahnschrift";
    float barX = 68, barW = 1144, barY = 650;
    bool rtl = false; // Arabic: everything is drawn mirrored, and text and tick are turned back

    Pen(Gfx& gfx, float s) : g(gfx), S(s)
    {
        need(g.d2->CreateSolidColorBrush(D2D1::ColorF(1, 1, 1), &ink), "brush");
        auto stops = [&](std::initializer_list<D2D1_GRADIENT_STOP> l) { Com<ID2D1GradientStopCollection> c; need(g.d2->CreateGradientStopCollection(l.begin(), (UINT)l.size(), &c), "gradient"); return c; };
        auto white = [](float a) { return D2D1::ColorF(1, 1, 1, a); };
        need(g.d2->CreateLinearGradientBrush(D2D1::LinearGradientBrushProperties({ -90, 0 }, { 90, 0 }), stops({ { 0, white(0) }, { 0.5f, white(1) }, { 1, white(0) } }), &shine), "gradient");
        need(g.d2->CreateRadialGradientBrush(D2D1::RadialGradientBrushProperties({ 0, 0 }, { 0, 0 }, 1, 1), stops({ { 0, white(0.75f) }, { 0.35f, white(0.22f) }, { 1, white(0) } }), &glow), "gradient");
        need(g.d2->CreateRadialGradientBrush(D2D1::RadialGradientBrushProperties({ 0, 0 }, { -0.3f, -0.45f }, 1, 1), stops({ { 0, white(1) }, { 0.55f, D2D1::ColorF(0.74f, 0.76f, 0.79f) }, { 1, D2D1::ColorF(0.42f, 0.44f, 0.47f) } }), &bead), "gradient");
        need(g.d2f->CreateStrokeStyle(D2D1::StrokeStyleProperties(D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_LINE_JOIN_ROUND), nullptr, 0, &round), "line");
        for (int i = 0; i < 2; i++) // the ring of the small logo: the half behind the ball and the half before it
        {
            Com<ID2D1PathGeometry>& r = i ? ringFront : ringBack; Com<ID2D1GeometrySink> k; need(g.d2f->CreatePathGeometry(&r), "shape"); need(r->Open(&k), "shape");
            k->BeginFigure({ -21, 0 }, D2D1_FIGURE_BEGIN_HOLLOW); k->AddArc({ { 21, 0 }, { 21, 7 }, 0, i ? D2D1_SWEEP_DIRECTION_COUNTER_CLOCKWISE : D2D1_SWEEP_DIRECTION_CLOCKWISE, D2D1_ARC_SIZE_SMALL }); k->EndFigure(D2D1_FIGURE_END_OPEN); need(k->Close(), "shape");
        }
        Com<IDWriteFontCollection> fc; UINT32 at; BOOL has = FALSE; if (SUCCEEDED(g.dw->GetSystemFontCollection(&fc))) fc->FindFamilyName(face, &at, &has); if (!has) face = L"Segoe UI";
    }
    void to(float x, float y, float k = 1) { g.d2->SetTransform(rtl ? D2D1::Matrix3x2F(-S * k, 0, 0, S * k, (LW - x) * S, y * S) : D2D1::Matrix3x2F(S * k, 0, 0, S * k, x * S, y * S)); }
    void put(IDWriteTextLayout* l, float x, float y, float w, ID2D1Brush* b) // w: the width it was laid out in
    {
        if (!rtl) { g.d2->DrawTextLayout({ x, y }, l, b); return; }
        g.d2->SetTransform(D2D1::Matrix3x2F(S, 0, 0, S, 0, 0)); g.d2->DrawTextLayout({ LW - x - w, y }, l, b); home();
    }
    void home() { to(0, 0); }
    ID2D1SolidColorBrush* tint(float a, float r = 1, float gr = 1, float b = 1) { ink->SetColor(D2D1::ColorF(r, gr, b, clamp01(a))); return ink; }

    IDWriteTextLayout* layout(const std::wstring& s, float size, bool bold, float w, int align, const wchar_t* font)
    {
        std::wstring key = s + L"|" + std::to_wstring((int)(size * 10)) + (bold ? L"b" : L"n") + std::to_wstring((int)w) + L"," + std::to_wstring(align) + (rtl ? L"r" : L"l");
        auto i = cache.find(key); if (i != cache.end()) return i->second;
        if (cache.size() > 500) cache.clear();
        Com<IDWriteTextFormat> f; Com<IDWriteTextLayout> l;
        need(g.dw->CreateTextFormat(font ? font : rtl ? L"Segoe UI" : face, nullptr, bold ? DWRITE_FONT_WEIGHT_SEMI_BOLD : DWRITE_FONT_WEIGHT_NORMAL, DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, size, rtl ? L"ar" : L"en-us", &f), "font");
        need(g.dw->CreateTextLayout(s.c_str(), (UINT32)s.size(), f, w, 400, &l), "text");
        l->SetTextAlignment(align == 1 ? DWRITE_TEXT_ALIGNMENT_CENTER : align == 2 ? DWRITE_TEXT_ALIGNMENT_TRAILING : DWRITE_TEXT_ALIGNMENT_LEADING);
        if (rtl) l->SetReadingDirection(DWRITE_READING_DIRECTION_RIGHT_TO_LEFT); // "leading" is then the right side
        if (rtl && w > 5000) l->SetLineSpacing(DWRITE_LINE_SPACING_METHOD_UNIFORM, size * 1.2f, size * 0.98f);
        if (w > 5000) l->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP); else l->SetLineSpacing(DWRITE_LINE_SPACING_METHOD_UNIFORM, size * 1.4f, size * 1.1f);
        return cache[key] = l;
    }
    // The end: the bar runs together into one drop of light, the drop rises, draws a ring to both sides, and the tick lands in it.
    void seal(float q, float t, float a, const float* tone)
    {
        if (a < 0.004f) return;
        const float X = 640, Y = 246, R = 74, P = 3.14159265f; home(); auto col = [&](float k, float white) { return tint(a * k, mix(tone[0], 1, white), mix(tone[1], 1, white), mix(tone[2], 1, white)); };
        auto light = [&](float x, float y, float r, float k) { if (k < 0.004f) return; glow->SetTransform(D2D1::Matrix3x2F::Scale(r, r) * D2D1::Matrix3x2F::Translation(x, y)); glow->SetOpacity(a * k); g.d2->FillEllipse({ { x, y }, r, r }, glow); };
        float in = ease(span(q, 0, 0.5f)), up_ = ease(span(q, 0.42f, 0.92f)), ringed = ease(span(q, 0.88f, 1.5f)), tick = out(span(q, 1.42f, 1.78f)), hit = span(q, 1.5f, 2.5f);
        float y0 = barY, foot = Y + R;
        if (q < 0.55f) { float half = barW / 2 * (1 - in); g.d2->FillRoundedRectangle({ { X - half, y0 - 2, X + half, y0 + 2 }, 2, 2 }, col(1, 0.6f)); light(X - half, y0, 34, 0.7f); light(X + half, y0, 34, 0.7f); light(X, y0, 40 + 60 * in, in); }
        if (q > 0.36f && q < 1.05f) // the drop, with a tail of light
        {
            float y = mix(y0, foot, up_), k = clamp01((q - 0.36f) / 0.08f) * (1 - span(q, 0.92f, 1.05f)), tail = 150 * sinf(P * up_);
            for (int i = 0; i < 14; i++) light(X, y + tail * i / 14, 26 - i * 1.4f, k * 0.55f * (1 - i / 14.f)); light(X, y, 52, k); g.d2->FillEllipse({ { X, y }, 6, 6 }, col(k, 0.85f));
        }
        if (ringed > 0)
        {
            float breathe = 1 + 0.05f * sinf(t * 2.1f) * span(q, 2, 3); light(X, Y, R * 2.3f * breathe, 0.34f * ringed);
            Com<ID2D1PathGeometry> f; Com<ID2D1GeometrySink> k; const int N = 64;
            if (SUCCEEDED(g.d2f->CreatePathGeometry(&f)) && SUCCEEDED(f->Open(&k)))
            {
                for (int i = -N; i <= N; i++) { float w = P / 2 + P * ringed * i / N; D2D1_POINT_2F p = { X + R * cosf(w), Y + R * sinf(w) }; if (i == -N) k->BeginFigure(p, D2D1_FIGURE_BEGIN_HOLLOW); else k->AddLine(p); }
                k->EndFigure(D2D1_FIGURE_END_OPEN); if (SUCCEEDED(k->Close())) { g.d2->DrawGeometry(f, col(0.16f, 0.2f), 15); g.d2->DrawGeometry(f, col(0.28f, 0.3f), 9); g.d2->DrawGeometry(f, col(1, 0.78f), 4.2f); }
            }
            if (ringed < 1) for (int s = -1; s <= 1; s += 2) { float w = P / 2 + s * P * ringed; light(X + R * cosf(w), Y + R * sinf(w), 34, 0.95f); }
        }
        if (tick > 0) // never mirrored: a tick is a tick
        {
            const D2D1_POINT_2F p[3] = { { -31, 2 }, { -9, 24 }, { 33, -22 } }; float land = 1 + 0.16f * sinf(P * span(q, 1.55f, 1.95f)), first = 31.1f, all = first + 62.3f, at = all * tick, side = rtl ? -1.f : 1.f;
            auto pt = [&](const D2D1_POINT_2F& v) { return D2D1::Point2F(X + side * v.x * land, Y + v.y * land); }; auto part = [&](int n, float w) { return pt({ mix(p[n].x, p[n + 1].x, w), mix(p[n].y, p[n + 1].y, w) }); };
            Com<ID2D1PathGeometry> f; Com<ID2D1GeometrySink> k;
            if (SUCCEEDED(g.d2f->CreatePathGeometry(&f)) && SUCCEEDED(f->Open(&k))) { k->BeginFigure(pt(p[0]), D2D1_FIGURE_BEGIN_HOLLOW); k->AddLine(part(0, clamp01(at / first))); if (at > first) k->AddLine(part(1, (at - first) / (all - first))); k->EndFigure(D2D1_FIGURE_END_OPEN); if (SUCCEEDED(k->Close())) { g.d2->DrawGeometry(f, col(0.22f, 0.3f), 17, round); g.d2->DrawGeometry(f, tint(a), 8.5f, round); } }
        }
        if (hit > 0 && hit < 1) // the ring rings: a wave goes out, and sparks with it
        {
            float o = out(hit), k = (1 - hit) * (1 - hit); g.d2->DrawEllipse({ { X, Y }, R + 170 * o, R + 170 * o }, col(0.6f * k, 0.5f), 1 + 5 * (1 - o));
            for (int i = 0; i < 22; i++) { float w = i * 2.399963f, away = R + (60 + 95 * fmodf(i * 0.618f, 1)) * o, z = 2.8f * (1 - hit) + 0.4f; light(X + away * cosf(w), Y + away * sinf(w), z * 6, 0.7f * k); g.d2->FillEllipse({ { X + away * cosf(w), Y + away * sinf(w) }, z, z }, col(k, 0.8f)); }
        }
    }
    // align: 0 from x, 1 around x, 2 up to x
    void text(const std::wstring& s, float size, bool bold, float x, float y, float a, int align = 0, const wchar_t* font = nullptr)
    {
        if (a < 0.004f) return;
        IDWriteTextLayout* l = layout(s, size, bold, 6000, align, font);
        put(l, align == 1 ? x - 3000 : align == 2 ? x - 6000 : x, y, 6000, tint(a));
    }
    void para(const std::wstring& s, float size, float x, float y, float w, float a, int align = 0) { if (a >= 0.004f) { IDWriteTextLayout* l = layout(s, size, false, w, align, nullptr); put(l, x, y, w, tint(a)); } }
    float width(const std::wstring& s, float size, bool bold) { DWRITE_TEXT_METRICS m; layout(s, size, bold, 6000, 0, nullptr)->GetMetrics(&m); return m.widthIncludingTrailingWhitespace; }
    // A ribbon of light, woven from threads like the waves behind the logo. The small logo at its head pulls it along.
    void bar(float p, float t, float paused, float a, const float* tone)
    {
        if (a < 0.004f) return;
        float at = p * barW, lively = 1 - 0.8f * paused; to(barX, barY); auto col = [&](float k, float white = 0) { return tint(a * k, mix(tone[0], 1, white), mix(tone[1], 1, white), mix(tone[2], 1, white)); };
        g.d2->FillRoundedRectangle({ { 0, -1.5f, barW, 1.5f }, 1.5f, 1.5f }, tint(0.16f * a));
        for (int i = 1; i < 10; i++) { float x = barW * i / 10; g.d2->FillEllipse({ { x, 0 }, 2.6f, 2.6f }, x < at ? col(0.9f, 0.6f) : tint(0.28f * a)); }
        if (at > 3)
        {
            const int N = 150; D2D1_POINT_2F line[4][N + 1];
            for (int j = 0; j < 4; j++) for (int i = 0; i <= N; i++)
            {
                float x = at * i / N, end = clamp01(x / 60) * clamp01((at - x) / 120), h = (5 + 9 * powf(0.5f + 0.5f * sinf(x * 0.008f - t * 1.3f), 2)) * lively * end * end * (3 - 2 * end);
                line[j][i] = { x, h * sinf(x * (0.021f + 0.004f * j) - t * (3.4f + 0.5f * j) + j * 1.7f) };
            }
            for (int i = 4; i > 0; i--) g.d2->FillRoundedRectangle({ { 0, -2.f - i * 2.6f, at, 2.f + i * 2.6f }, 2 + i * 2.6f, 2 + i * 2.6f }, col(0.045f));
            for (int j = 0; j < 3; j++) // cloth between the threads
            {
                Com<ID2D1PathGeometry> f; Com<ID2D1GeometrySink> k; if (FAILED(g.d2f->CreatePathGeometry(&f)) || FAILED(f->Open(&k))) break;
                k->SetFillMode(D2D1_FILL_MODE_WINDING); k->BeginFigure(line[j][0], D2D1_FIGURE_BEGIN_FILLED); k->AddLines(line[j] + 1, N); for (int i = N; i >= 0; i--) k->AddLine(line[j + 1][i]); k->EndFigure(D2D1_FIGURE_END_CLOSED); if (SUCCEEDED(k->Close())) g.d2->FillGeometry(f, col(0.26f, 0.12f * j));
            }
            for (int j = 0; j < 4; j++)
            {
                Com<ID2D1PathGeometry> f; Com<ID2D1GeometrySink> k; if (FAILED(g.d2f->CreatePathGeometry(&f)) || FAILED(f->Open(&k))) break;
                k->BeginFigure(line[j][0], D2D1_FIGURE_BEGIN_HOLLOW); k->AddLines(line[j] + 1, N); k->EndFigure(D2D1_FIGURE_END_OPEN); if (FAILED(k->Close())) break; g.d2->DrawGeometry(f, col(0.85f, 0.25f + 0.12f * j), 1.5f);
                for (int q = 0; q < 2; q++) { float x = fmodf(t * 260 + j * 330.f + q * 620, 1240) - 60; shine->SetTransform(D2D1::Matrix3x2F::Translation(x, 0)); shine->SetOpacity(a * lively); if (x < at + 90) g.d2->DrawGeometry(f, shine, 2.4f); } // light runs along the threads
            }
            g.d2->FillRoundedRectangle({ { 0, -1.6f, at, 1.6f }, 1.6f, 1.6f }, col(0.95f, 0.7f));
        }
        auto place = [&](float q) { return D2D1::Matrix3x2F::Scale(q, q) * D2D1::Matrix3x2F::Translation(at, 0); }; float r = 44 + 6 * sinf(t * 4.2f) * lively;
        g.d2->FillEllipse({ { at, 0 }, 17, 17 }, col(0.22f)); glow->SetTransform(place(r)); glow->SetOpacity(a * mix(0.8f, 0.3f, paused)); g.d2->FillEllipse({ { at, 0 }, r, r }, glow);
        D2D1_MATRIX_3X2_F was; g.d2->GetTransform(&was); auto tilt = D2D1::Matrix3x2F::Rotation(-24 + 9 * sinf(t * 1.7f)) * D2D1::Matrix3x2F::Translation(at, 0) * was;
        g.d2->SetTransform(tilt); g.d2->DrawGeometry(ringBack, tint(a * 0.65f, 0.80f, 0.84f, 0.90f), 2.4f); g.d2->SetTransform(was);
        bead->SetTransform(place(9.5f)); bead->SetOpacity(a); g.d2->FillEllipse({ { at, 0 }, 9.5f, 9.5f }, bead);
        g.d2->SetTransform(tilt); g.d2->DrawGeometry(ringFront, tint(a, 0.97f, 0.98f, 1), 2.8f); home();
    }
};

// ---------------------------------------------------------------- the show
struct App
{
    enum Phase { INTRO, WELCOME, INSTALL, COMPLETE, LAUNCH } phase = INTRO;
    Setup setup; Pictures pics; std::unique_ptr<Gfx> g; std::unique_ptr<Surface2D> small, big; std::unique_ptr<Pen> pen; std::unique_ptr<Live> live;
    float t = 0, since = 0, dt = 0.016f; // clock, time in this phase
    float aWelcome = 0, aInstall = 0, aDone = 0, aAsk = 0, aFail = 0, aPause = 0, aHurry = 1, leave = 0; bool ask = false, leaving = false, wasPaused = false, failed = false;
    float progress = 0, full = 0; // the bar follows the real progress smoothly
    int scene = 0, next = -1, wantScene = -1; int warm = 0; float tone[3] = { 0.8f, 0.87f, 1 }, flow = 0; // the colour of the bar, and its own clock, which stops with the install
    const float INK = 2.1f; // seconds from one game to the next
    float cross = 0, sceneAge = 0;
    bool wantArabic = arabic, turned = false; float dip = 0, tongue = wantArabic ? 1.f : 0.f; // the words fade out, change and come back
    int feature = 0, before = -1; float featureAge = 0;
    struct { float x = 640, y = 308, high = 172; } pose; // the logo: its middle and height
    float play = -0.35f, aMark = 1, aName = 1, aCorner = 0; bool sang = false; // how long the logo has been moving; its name in the corner; its sound was started
    float lit = 0, turn = wantArabic ? 1.f : 0.f, pulse = 1; // the silk: how bright it is, and 1 when it is mirrored
    int colour = 0; float picked[COLOUR_COUNT] = {}; V4 glow, shine; // the colour of the silk, which goes along to the launcher
    // pointer and keyboard
    float mx = 0, my = 0; bool down = false, up = false, keys = false; int active = 0, focus = 0, pressed = 0; std::map<int, float> hover; std::vector<int> order; std::vector<RECT> hot; bool over = false;
    // speed
    std::vector<std::pair<double, uint64_t>> samples; double sampled = 0, shown = 0; std::wstring speed = L"", left = L"";
    // hand-over
    std::atomic<int> launched{ 0 }; std::atomic<double> seen{ 0 }; std::thread starter; bool onBig = false, started = false; double bigSince = 0, silkFrom = 0;
    // test
    std::vector<float> times; std::vector<int> timePhase; std::string log; int shot = 0; double testAt = 0; int testStep = 0; uint64_t testDone = 0; bool skip = false; std::vector<std::pair<float, std::string>> slow;

    ~App() { if (starter.joinable()) starter.join(); }

    // Background 0 is the silk of the launcher's welcome screen. Then come the pictures; with fewer than three, the silk's other places join in
    int backgrounds() { int n = pics.ready; return n < 3 ? n + MOODS - 1 : n; }
    Shown background(int n) { Shown s; int k = pics.ready; if (n < 1) return s; if (n <= k) { s.view = pics.pic[n - 1].view; s.w = pics.pic[n - 1].w; s.h = pics.pic[n - 1].h; s.mood = n; s.map = pics.pic[n - 1].map; s.back = pics.pic[n - 1].back; s.poster = n - 1; } else s.mood = (n - k - 1) % (MOODS - 1) + 1; return s; }

    float drift[3] = {}; // the logo's own speed
    static void glide(float& v, float& sp, float to, float w, float dt) { float x = v - to, k = (sp + w * x) * dt, e = expf(-w * dt); sp = (sp - w * k) * e; v = to + (x + k) * e; }
    static void near_(float& v, float to, float k, float dt) { v += (to - v) * (1 - expf(-k * dt)); }
    void go(Phase p) { phase = p; since = 0; focus = 0; }

    // ------------------------------------------------ controls
    bool control(int id, float x, float y, float w, float h, float a, bool on = true)
    {
        if (a < 0.5f || !on) { near_(hover[id], 0, 12, dt); return false; }
        float x0 = arabic ? LW - x - w : x; RECT r = { (LONG)(x0 * sh.S), (LONG)(y * sh.S), (LONG)((x0 + w) * sh.S), (LONG)((y + h) * sh.S) }; hot.push_back(r); order.push_back(id);
        bool in = mx >= x && mx < x + w && my >= y && my < y + h; if (in) over = true;
        if (in && down) { active = id; focus = 0; keys = false; }
        near_(hover[id], in || (keys && focus == id) ? 1.f : 0.f, 14, dt);
        bool hit = in && up && active == id; if (pressed == id) { pressed = 0; hit = true; }
        return hit;
    }
    void ring(int id, const D2D1_ROUNDED_RECT& r, float a) { if (keys && focus == id) { D2D1_ROUNDED_RECT q = { { r.rect.left - 4, r.rect.top - 4, r.rect.right + 4, r.rect.bottom + 4 }, r.radiusX + 4, r.radiusY + 4 }; g->d2->DrawRoundedRectangle(q, pen->tint(a * 0.9f), 2); } }
    bool button(int id, const std::wstring& s, float x, float y, float w, float h, float a, bool main)
    {
        bool hit = control(id, x, y, w, h, a); if (a < 0.004f) return hit;
        float v = hover[id], push = active == id && mx >= x && mx < x + w && my >= y && my < y + h ? 1.f : 0.f, grow = main ? v * 2 - push * 2 : 0; D2D1_ROUNDED_RECT r = { { x - grow, y - grow, x + w + grow, y + h + grow }, h / 2 + grow, h / 2 + grow };
        if (main)
        {
            float q = w * 0.62f; pen->glow->SetTransform(D2D1::Matrix3x2F::Scale(q, h * 1.25f) * D2D1::Matrix3x2F::Translation(x + w / 2, y + h / 2)); pen->glow->SetOpacity(a * (0.16f + 0.05f * sinf(t * 2.1f) + 0.22f * v)); g->d2->FillRectangle({ x - w, y - h * 1.5f, x + w * 2, y + h * 2.5f }, pen->glow);
            g->d2->FillRoundedRectangle(r, pen->tint(a * (0.90f + 0.10f * v), 0.93f, 0.945f, 0.965f));
            IDWriteTextLayout* l = pen->layout(T(s.c_str()), 22, true, 6000, 1, nullptr); pen->put(l, x + w / 2 - 3000, y + h / 2 - 14.5f, 6000, pen->tint(a, 0.05f, 0.06f, 0.085f));
        }
        else
        {
            g->d2->FillRoundedRectangle(r, pen->tint(a * (0.09f + 0.13f * v))); r.rect.left += 0.75f; r.rect.top += 0.75f; r.rect.right -= 0.75f; r.rect.bottom -= 0.75f;
            g->d2->DrawRoundedRectangle(r, pen->tint(a * (0.22f + 0.4f * v)), 1.5f); pen->text(T(s.c_str()), 17, true, x + w / 2, y + h / 2 - 11.5f, a * 0.95f, 1);
        }
        ring(id, r, a); return hit;
    }
    // Two lines that are an X, a minus, or nothing but a round field
    bool corner(int id, float x, float y, bool cross)
    {
        float a = aWelcome > aInstall ? aWelcome : aInstall; a = std::max(std::max(a, aDone), aFail) * (1 - leave) * (1 - dip); if (phase == LAUNCH) a *= aDone;
        bool hit = control(id, x, y, 40, 40, a); if (a < 0.004f) return hit;
        g->d2->FillEllipse({ { x + 20, y + 20 }, 18, 18 }, pen->tint(a * 0.16f * hover[id])); ID2D1Brush* b = pen->tint(a * (0.65f + 0.35f * hover[id]));
        if (cross) { g->d2->DrawLine({ x + 14.5f, y + 14.5f }, { x + 25.5f, y + 25.5f }, b, 1.8f); g->d2->DrawLine({ x + 25.5f, y + 14.5f }, { x + 14.5f, y + 25.5f }, b, 1.8f); } else g->d2->DrawLine({ x + 13.5f, y + 21 }, { x + 26.5f, y + 21 }, b, 1.8f);
        ring(id, { { x + 2, y + 2, x + 38, y + 38 }, 18, 18 }, a); return hit;
    }

    // ------------------------------------------------ numbers
    void measure()
    {
        double n = now(); uint64_t d = setup.done;
        if (setup.paused) { samples.clear(); return; }
        if (n - sampled > 0.1) { sampled = n; samples.push_back({ n, d }); if (samples.size() > 26) samples.erase(samples.begin()); }
        if (n - shown > 0.5 && samples.size() > 4)
        {
            shown = n; double s = (samples.back().second - samples.front().second) / (samples.back().first - samples.front().first); if (s <= 0) return;
            wchar_t b[64]; swprintf(b, 64, s > 99.5e6 ? T(L"%.0f MB/s") : T(L"%.1f MB/s"), s / 1e6); speed = b;
            int q = (int)ceil((setup.total - d) / s); if (q < 1) q = 1;
            left = q >= 90 ? minutesLeft((q + 30) / 60) : secondsLeft(q);
        }
    }
    // A newer setup over an older G-Port: it says so and asks. Nothing is touched before the answer, and there is nothing else to choose
    std::wstring versions() { return ltr(setup.old + L"  \x2192  " + GPORT_VERSION); }
    void begin()
    {
        arabic = wantArabic; dip = 0; progress = full = 0; samples.clear(); speed = L""; left = T(L"Getting ready"); failed = false; feature = 0; before = -1; featureAge = 0;
        setup.fast = opt.fast || setup.update; setup.begin(); go(INSTALL); wantScene = 1; sceneAge = 0;
    }
    void exitNow() { if (!leaving) { leaving = true; leave = 0; setup.cancel(); } }
    void askStop() { if (ask) return; ask = true; focus = 0; wasPaused = setup.paused; setup.pause(true); }
    void keep() { ask = false; focus = 0; setup.pause(wasPaused); }

    void launch()
    {
        go(LAUNCH); SetWindowPos(sh.wnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }
    void start() // on a thread of its own: starting a program can take a while
    {
        if (started) return; LARGE_INTEGER f; QueryPerformanceFrequency(&f); silkFrom = now() - t; long long from = (long long)(silkFrom * f.QuadPart); started = true; std::wstring dir = setup.dir; // the launcher goes on with the silk where it is here
        starter = std::thread([this, dir, from]
        {
            std::wstring exe = dir + L"\\G-Port.exe", cmd = L"\"" + exe + L"\" --after-setup " + std::to_wstring(from); STARTUPINFOW si = { sizeof si }; PROCESS_INFORMATION pi = {};
            if (!CreateProcessW(exe.c_str(), &cmd[0], nullptr, nullptr, FALSE, 0, nullptr, dir.c_str(), &si, &pi)) { launched = -1; return; }
            AllowSetForegroundWindow(pi.dwProcessId); launched = (int)pi.dwProcessId;
            struct Find { DWORD id; bool ok; } f = { pi.dwProcessId, false };
            for (double e = now() + 20; now() < e && !f.ok && WaitForSingleObject(pi.hProcess, 50) == WAIT_TIMEOUT;)
                EnumWindows([](HWND w, LPARAM p) -> BOOL { Find* q = (Find*)p; DWORD id = 0; GetWindowThreadProcessId(w, &id); RECT r; if (id == q->id && IsWindowVisible(w) && GetWindowRect(w, &r) && r.right - r.left > 400) q->ok = true; return !q->ok; }, (LPARAM)&f);
            CloseHandle(pi.hThread); CloseHandle(pi.hProcess); seen = now();
        });
    }

    // ------------------------------------------------ one frame of time
    void input()
    {
        std::vector<Event> ev; { std::lock_guard<std::mutex> l(sh.lock); ev.swap(sh.events); }
        auto side = [](float x) { return arabic ? LW - x : x; }; mx = side(sh.mx / sh.S); my = sh.my / sh.S; down = up = false; if (!down && active && up) active = 0;
        for (Event& e : ev)
        {
            if (e.kind == Event::DOWN) { down = true; mx = side(e.x); my = e.y; }
            else if (e.kind == Event::UP) { up = true; mx = side(e.x); my = e.y; }
            else if (e.kind == Event::FOLDER) { setup.dir = e.text; }
            else if (e.kind == Event::CLOSE || (e.kind == Event::KEY && e.key == VK_ESCAPE)) { if (ask) keep(); else if (phase == INSTALL && !failed) askStop(); else if (phase != LAUNCH) exitNow(); }
            else if (e.kind == Event::KEY && phase == INTRO) play = std::max(play, MARK_RUNS);
            else if (e.kind == Event::KEY && e.key == VK_TAB && !order.empty())
            {
                keys = true; auto i = std::find(order.begin(), order.end(), focus); int n = (int)order.size(), k = i == order.end() ? -1 : (int)(i - order.begin());
                focus = order[GetKeyState(VK_SHIFT) < 0 ? (k <= 0 ? n - 1 : k - 1) : (k + 1) % n];
            }
            else if (e.kind == Event::KEY && (e.key == VK_RETURN || e.key == VK_SPACE)) pressed = keys && focus ? focus : ask ? 20 : failed ? 30 : phase == WELCOME ? 1 : phase == INSTALL ? 10 : phase == COMPLETE ? 15 : 0;
            else if (e.kind == Event::KEY && phase == INSTALL && (e.key == VK_LEFT || e.key == VK_RIGHT)) pick((feature + ((e.key == VK_LEFT) != arabic ? FEATURE_COUNT - 1 : 1)) % FEATURE_COUNT);
        }
        if (phase == INTRO && down) play = std::max(play, MARK_RUNS);
    }
    void paintIn(int n) { colour = n; setup.colour = COLOURS[n].name; }
    void pick(int n) { if (n == feature) return; before = feature; feature = n; featureAge = 0; }

    void advance()
    {
        t += dt; if (started) t += (float)(now() - silkFrom - t) * std::min(1.f, dt * 5); since += dt; sceneAge += dt; featureAge += dt;
        auto to = [&](float& v, bool on, float k = 6) { near_(v, on ? 1.f : 0.f, k, dt); if (fabsf(v - on) < 0.002f) v = on; };
        if (leaving) leave = std::min(1.f, leave + dt / 0.32f);
        if (wantArabic != arabic) { dip = std::min(1.f, dip + dt / 0.14f); if (dip >= 1) { arabic = wantArabic; keys = false; hover.clear(); } } else dip = std::max(0.f, dip - dt / 0.30f);
        near_(tongue, wantArabic ? 1.f : 0.f, 15, dt); turn = clamp01(turn + (wantArabic ? dt : -dt) / 0.7f); lit = ease(span(t, 0, 1.1f));
        { auto dye = [&](V4& v, const V4& c) { near_(v.x, c.x, 6, dt); near_(v.y, c.y, 6, dt); near_(v.z, c.z, 6, dt); }; dye(glow, COLOURS[colour].glow); dye(shine, COLOURS[colour].shine); for (int i = 0; i < COLOUR_COUNT; i++) near_(picked[i], colour == i ? 1.f : 0.f, 12, dt); }

        // the pictures behind
        if (next >= 0) { cross += dt / (phase == LAUNCH ? 0.8f : INK); if (cross >= 1) { scene = next; next = -1; cross = 0; sceneAge = 0; } }
        if ((phase == INSTALL || phase == COMPLETE) && next < 0 && wantScene < 0 && sceneAge > 2.4f) wantScene = scene % backgrounds() + 1;
        if (next < 0 && wantScene >= 0) { if (wantScene != scene) { next = wantScene; cross = 0; } wantScene = -1; }

        // the logo: it moves as in the launcher's welcome screen
        play += dt; auto place = [&](float x, float y, float h, float k) { glide(pose.x, drift[0], x, k * 1.7f, dt); glide(pose.y, drift[1], y, k * 1.7f, dt); glide(pose.high, drift[2], h, k * 1.7f, dt); };
        if (!sang && play >= 0) { sang = true; if (!opt.test && opt.look.empty()) if (HRSRC r = FindResourceW(nullptr, L"LOGOSOUND", MAKEINTRESOURCEW(10))) PlaySoundW((LPCWSTR)LockResource(LoadResource(nullptr, r)), nullptr, SND_MEMORY | SND_ASYNC | SND_NODEFAULT); } // the launcher's own sound for its logo, once, and nothing else
        if (phase == INTRO) { if (play >= MARK_RUNS) go(WELCOME); }
        if (phase == WELCOME) place(640, 186, 172, 3.6f);
        else if (phase == INSTALL || phase == COMPLETE) place(arabic ? LW - 84 : 84, 54, 55, 4.2f);
        else if (phase == LAUNCH) { if (wantScene < 0 && next != 0 && scene != 0) { if (next >= 0) { if (cross > 0.5f) scene = next; next = -1; cross = 0; sceneAge = 0; } wantScene = 0; } } // back to the silk the launcher begins with. The logo stays where it is: the launcher has its own, and two that move one after the other are one too many

        // the install
        { int n = next >= 0 ? next : scene; const float plain[3] = { 0.8f, 0.87f, 1 }, *c = n >= 1 && n <= pics.ready ? POSTERS[n - 1].tone : plain; for (int i = 0; i < 3; i++) near_(tone[i], c[i], 3.2f, dt); flow += dt * (1 - 0.88f * aPause); }
        if (phase == INSTALL)
        {
            float real = setup.pack.total ? (float)((double)setup.done / std::max<uint64_t>(setup.total, 1)) : 0; near_(progress, real, setup.fast ? 7.f : 5.f, dt); measure();
            int s = setup.state;
            if (s == Setup::DONE) { if (progress > 0.997f) progress = 1; full += progress >= 1 ? dt : 0; if (full > 0.7f && since > (setup.update ? 3.2f : 0) && !ask) go(COMPLETE); }
            else if (s == Setup::FAILED && !failed) { failed = true; ask = false; focus = 0; }
            if (!ask && !setup.update && featureAge > FEATURE_SECONDS) pick((feature + 1) % FEATURE_COUNT);
        }
        to(aWelcome, phase == WELCOME && !failed); to(aName, phase <= WELCOME && !failed); to(aInstall, phase == INSTALL && !failed); to(aDone, phase == COMPLETE, 4.5f); to(aCorner, (phase == INSTALL || phase == COMPLETE) && !failed); to(aAsk, ask, 11); to(aFail, failed, 8); to(aPause, setup.paused && phase == INSTALL, 9); to(aHurry, !setup.fast, 9);

        if (phase == LAUNCH)
        {
            if (since > 1.35f) start(); aMark = 1 - ease(span(since, 0.05f, 0.6f)); // it is gone before the window grows
            if (launched < 0) { launched = 0; setup.error = T(L"G-Port could not be started. Open it from the Start menu."); }
            bool shown_ = seen > 0 && now() - seen > 1.05, late = since > 24 || (started && !setup.error.empty()); if (shown_ || late) { leave += dt / 0.45f; if (leave >= 1) leaving = true; }
        }
        if (leaving && leave >= 1) sh.quit = true;
    }

    // ------------------------------------------------ what is seen
    void paint()
    {
        hot.clear(); order.clear(); over = false; Pen& d = *pen; d.rtl = arabic; d.home();
        bool free_ = !ask && !failed; float S = sh.S;
        live->mark(pose.x * S, pose.y * S, pose.high * S, play, aMark); { bool there = phase <= WELCOME; float h = there ? pose.high : 172, y = (there ? pose.y : 186) + h / 2; live->name(640 * S, y * S, h * MARK_NAME * S, play, aName); } d.home();
        // welcome
        {
            float lit = aWelcome * out(span(phase == WELCOME ? since : 9, 0.7f, 1.4f)), a = aWelcome * (1 - ease(dip)), q = phase == WELCOME ? since : 9, b = a * out(span(q, 0.15f, 0.9f)), c = a * out(span(q, 0.45f, 1.1f)), e = a * out(span(q, 0.7f, 1.4f));
            if (setup.update) { d.text(T(L"An update is available"), 28, true, 640, 420 + 10 * (1 - b), b, 1); d.text(versions(), 20, false, 640, 460 + 10 * (1 - b), b * 0.8f, 1); }
            else { std::wstring s = T(L"All your games in one place"); if (!setup.old.empty()) { wchar_t z[128]; swprintf(z, 128, T(L"G-Port %ls is already installed"), ltr(setup.old).c_str()); s = z; } d.text(s, 22, false, 640, 430 + 10 * (1 - b), b * 0.8f, 1); }
            if (button(1, setup.update ? L"Update" : setup.old.empty() ? L"Get started" : L"Install again", 510, (setup.update ? 512 : 492) + 14 * (1 - c), 260, 60, c * (free_ ? 1 : 0.4f), true) && phase == WELCOME && free_) begin();
            if (setup.update)
            {
                if (button(4, L"Not now", 575, 592, 130, 38, e * (free_ ? 1 : 0.4f), false) && phase == WELCOME && free_) exitNow();
                d.text(T(L"Your games, settings, pictures and music stay as they are."), 16, false, 640, 650, e * 0.6f, 1);
            }
            else
            { // the language, each in its own words; English stays on the left and Arabic on the right
                const float w = 104, h = 34, x = 640 - w, y = 22; g->d2->FillRoundedRectangle({ { x, y, x + 2 * w, y + h }, 17, 17 }, d.tint(lit * 0.09f)); g->d2->DrawRoundedRectangle({ { x, y, x + 2 * w, y + h }, 17, 17 }, d.tint(lit * 0.22f), 1.4f);
                float at = x + w * (d.rtl ? 1 - tongue : tongue); g->d2->FillRoundedRectangle({ { at + 3, y + 3, at + w - 3, y + h - 3 }, 14, 14 }, d.tint(lit * 0.92f, 0.93f, 0.945f, 0.965f));
                for (int i = 0; i < 2; i++)
                {
                    float z = x + w * (d.rtl ? 1 - i : i), on = i ? tongue : 1 - tongue, c = 0.55f + 0.45f * std::max(on, hover[60 + i]); bool hit = control(60 + i, z, y, w, h, lit);
                    d.put(d.layout(i ? L"العربية" : L"English", 15.5f, true, 6000, 1, L"Segoe UI"), z + w / 2 - 3000, y + (d.rtl ? 7.5f : 6), 6000, d.tint(lit * c, mix(1, 0.05f, on), mix(1, 0.06f, on), mix(1, 0.085f, on)));
                    ring(60 + i, { { z + 3, y + 3, z + w - 3, y + h - 3 }, 14, 14 }, lit); if (hit && phase == WELCOME) wantArabic = i == 1;
                }
            }
            if (!setup.update)
            {
            std::wstring s, where = setup.dir; if (where.size() > 58) where = where.substr(0, 20) + L"\x2026" + where.substr(where.size() - 36);
            where = ltr(where); float w = d.width(where, 16, false), x = 640 - (w + 132) / 2; d.text(where, 16, false, x, 590, e * 0.66f);
            if (button(2, L"Change", x + w + 16, 583, 100, 34, e, false) && phase == WELCOME) PostMessageW(sh.wnd, MSG_FOLDER, 0, 0);
            s = T(L"Desktop shortcut"); w = d.width(s, 16, false); x = 640 - (w + 32) / 2; if (control(3, x - 8, 632, w + 48, 34, e) && phase == WELCOME) setup.wantDesktop = !setup.wantDesktop;
            if (e > 0.004f)
            {
                D2D1_ROUNDED_RECT r = { { x, 639, x + 20, 659 }, 5, 5 }; g->d2->FillRoundedRectangle(r, d.tint(e * (setup.wantDesktop ? 0.92f : 0.08f))); g->d2->DrawRoundedRectangle(r, d.tint(e * (0.4f + 0.4f * hover[3])), 1.4f);
                if (setup.wantDesktop) { ID2D1Brush* n = d.tint(e, 0.05f, 0.06f, 0.085f); auto tick = [&](float v) { return x + (d.rtl ? 20 - v : v); }; g->d2->DrawLine({ tick(5), 649.5f }, { tick(8.8f), 653.5f }, n, 2.2f); g->d2->DrawLine({ tick(8.8f), 653.5f }, { tick(15.4f), 645 }, n, 2.2f); }
                d.text(s, 16, false, x + 32, 639.5f, e * (0.66f + 0.3f * hover[3])); ring(3, { { x - 4, 635, x + w + 38, 663 }, 8, 8 }, e);
            }
            for (int i = 0; i < COLOUR_COUNT; i++) // the colour
            {
                float cx = 640 + (i - (COLOUR_COUNT - 1) / 2.f) * 38, cy = 688; if (control(70 + i, cx - 19, cy - 18, 38, 36, e) && phase == WELCOME) paintIn(i); if (e < 0.004f) continue;
                const V4 c = i ? COLOURS[i].shine : V4{ 0.93f, 0.945f, 0.965f }; float v = std::max(hover[70 + i], picked[i]), r = 8.5f + 1.5f * v;
                g->d2->FillEllipse({ { cx, cy }, r, r }, d.tint(e * (0.75f + 0.25f * v), c.x, c.y, c.z)); g->d2->DrawEllipse({ { cx, cy }, 14.5f, 14.5f }, d.tint(e * (0.9f * picked[i] + 0.3f * hover[70 + i] * (1 - picked[i])), c.x, c.y, c.z), 1.8f);
                ring(70 + i, { { cx - 14, cy - 14, cx + 14, cy + 14 }, 14, 14 }, e);
            }
            }
            wchar_t z[64]; swprintf(z, 64, L"G-Port %ls  \x00B7  %.0f MB", GPORT_VERSION, setup.pack.total / 1e6); if (!setup.update) d.text(ltr(z), 14, false, 1252, 688, e * 0.45f, 2);
        }
        if (aCorner > 0.004f) { live->name((arabic ? LW - 184 : 184) * sh.S, 26 * sh.S, 26 * sh.S, play, aCorner * (phase == INSTALL ? out(span(since, 0.25f, 1.1f)) : 1)); d.home(); }
        // installing
        if (aInstall > 0.004f)
        {
            float a = aInstall, in = phase == INSTALL ? out(span(since, 0.25f, 1.1f)) : 1, b = a * in;
            if (setup.update)
            {
                float v = b * out(span(since, 0.5f, 1.2f)), x = 64 + 26 * (1 - v); d.text(L"\xE895", 30, false, x, 314, v * 0.9f, 0, L"Segoe MDL2 Assets"); d.text(versions(), 42, true, x, 356, v); d.para(T(L"Your games, settings, pictures and music stay as they are."), 19, x, 416, 560, v * 0.82f);
            }
            else for (int i = 0; i < 2; i++)
            {
                int n = i ? feature : before; if (n < 0) continue; float q = i ? out(span(featureAge, before < 0 ? 0.5f : 0.28f, before < 0 ? 1.2f : 0.95f)) : 1 - out(span(featureAge, 0, 0.32f)); float v = b * q, x = 64 + (i ? 26 * (1 - q) : -26 * (1 - q)); if (v < 0.004f) continue; const Feature& f = FEATURES[n];
                d.text(f.icon, 30, false, x, 314, v * 0.9f, 0, L"Segoe MDL2 Assets"); d.text(T(f.title), 42, true, x, 356, v); d.para(T(f.text), 19, x, 416, 560, v * 0.82f);
            }
            if (!setup.update) for (int i = 0; i < FEATURE_COUNT; i++)
            {
                float x = 64 + i * 34.f; if (control(40 + i, x - 3, 488, 34, 26, b, free_)) pick(i); float on = i == feature ? 1.f : 0.f;
                g->d2->FillRoundedRectangle({ { x, 499, x + 26, 503 }, 2, 2 }, d.tint(b * (0.25f + 0.3f * hover[40 + i]))); if (on) g->d2->FillRoundedRectangle({ { x, 499, x + 26 * clamp01(featureAge / FEATURE_SECONDS), 503 }, 2, 2 }, d.tint(b * 0.95f)); ring(40 + i, { { x - 1, 494, x + 27, 508 }, 5, 5 }, b);
            }
            for (int i = 0; i < 2; i++) // whose picture this is
            {
                int n = i ? next : scene; if (n < 1 || n > pics.ready) continue; float v = b * (i ? out(cross * 2 - 1) : next >= 0 ? 1 - out(cross * 2.4f) : 1); if (v < 0.004f) continue; const Poster& p = POSTERS[n - 1];
                float gw = d.width(p.game, 16, true), pw = d.width(p.platform, 16, false), x = 1240 - gw - pw - 42; g->d2->FillRoundedRectangle({ { x, 502, 1240, 534 }, 16, 16 }, d.tint(v * 0.55f, 0.02f, 0.025f, 0.035f));
                d.text(p.game, 16, true, x + 16, 507, v); d.text(p.platform, 16, false, x + 26 + gw, 507, v * 0.72f);
            }
            float y = 24 * (1 - in);
            wchar_t z[96]; swprintf(z, 96, L"%d%%", (int)(progress * 100 + 0.0005f)); d.text(ltr(z), 46, true, 66, 563 + y, b);
            bool ps = setup.paused && !ask; d.text(progress >= 1 ? T(L"Finishing up") : ps || (ask && wasPaused) ? T(L"Paused") : T(setup.update ? L"Updating G-Port" : L"Installing G-Port"), 20, true, 186, 568 + y, b);
            swprintf(z, 96, T(L"%.1f of %.1f MB"), setup.total * progress / 1e6, setup.total / 1e6); d.text(z, 16, false, 186, 597 + y, b * 0.72f); float c = b * (1 - aPause);
            if (progress < 1) { d.text(speed, 16, false, 346, 597 + y, c * 0.72f); d.text(left, 16, false, 446, 597 + y, b * 0.72f); }
            bool busy = free_ && phase == INSTALL && setup.state == Setup::RUNNING; float bb = busy || ask ? b : b * 0.35f;
            float wide = d.rtl ? 1054 : 1080; // the Arabic word for Pause is longer
            if (!setup.update && button(11, L"Install at full speed", wide - 212, 568 + y, 200, 42, bb * aHurry, false) && busy) { setup.hurry(); if (setup.paused) setup.pause(false); samples.clear(); }
            bool hit = control(10, wide, 568 + y, 1212 - wide, 42, bb); float v = hover[10]; D2D1_ROUNDED_RECT r = { { wide, 568 + y, 1212, 610 + y }, 21, 21 };
            g->d2->FillRoundedRectangle(r, d.tint(bb * (0.88f + 0.12f * v), 0.93f, 0.945f, 0.965f)); ID2D1Brush* n = d.tint(bb, 0.05f, 0.06f, 0.085f); float ix = wide + 22, iy = 589 + y;
            if (setup.paused && !ask) { Com<ID2D1PathGeometry> none; for (int q = 0; q < 7; q++) { float z = ix + (d.rtl ? 6 - q : q) * 1.7f; g->d2->FillRectangle({ z, iy - 7 + q, z + 1.9f, iy + 7 - q }, n); } } else { g->d2->FillRectangle({ ix, iy - 7, ix + 4, iy + 7 }, n); g->d2->FillRectangle({ ix + 8, iy - 7, ix + 12, iy + 7 }, n); }
            IDWriteTextLayout* l = d.layout(T(setup.paused && !ask ? L"Resume" : L"Pause"), 17, true, 6000, 0, nullptr); d.put(l, wide + 46, iy - 11.5f, 6000, n); ring(10, r, bb); if (hit && busy) setup.pause(!setup.paused);
            d.barY = 650 + y; d.bar(progress, flow, aPause, b, tone);
        }
        // complete
        {
            float q = phase == COMPLETE ? since : 9, b = aDone * out(span(q, 1.75f, 2.45f)), c = aDone * out(span(q, 2.05f, 2.75f)); d.seal(q, t, phase == COMPLETE ? 1 : aDone, tone);
            d.text(T(setup.update ? L"G-Port is up to date" : L"G-Port is ready"), 46, true, 640, 392 + 16 * (1 - b), b, 1); d.text(setup.update ? versions() : T(setup.wantDesktop ? L"You'll find it on your desktop and in the Start menu" : L"You'll find it in the Start menu"), 19, false, 640, 456 + 12 * (1 - b), b * 0.75f, 1);
            if (button(15, L"Launch now", 510, 512 + 14 * (1 - c), 260, 60, c, true) && phase == COMPLETE) launch();
            if (button(16, L"Close", 585, 592, 110, 38, c, false) && phase == COMPLETE) exitNow();
        }
        if (corner(50, 1184, 14, false) && !onBig) ShowWindowAsync(sh.wnd, SW_MINIMIZE);
        if (corner(51, 1228, 14, true)) { if (ask) keep(); else if (phase == INSTALL && !failed) askStop(); else exitNow(); }
        // questions
        for (int i = 0; i < 2; i++)
        {
            float a = i ? aFail : aAsk; if (a < 0.004f) continue; float y = 12 * (1 - a); if (!i) g->d2->FillRectangle({ 0, 0, LW, LH }, d.tint(a * 0.62f, 0.02f, 0.025f, 0.035f));
            D2D1_ROUNDED_RECT r = { { 400, 252 + y, 880, 468 + y }, 18, 18 }; g->d2->FillRoundedRectangle(r, d.tint(a * 0.97f, 0.075f, 0.088f, 0.115f)); g->d2->DrawRoundedRectangle(r, d.tint(a * 0.16f), 1.2f);
            d.text(i ? T(setup.update ? L"G-Port was not updated" : L"G-Port was not installed") : T(setup.update ? L"Stop updating?" : L"Stop installing?"), 27, true, 640, 282 + y, a, 1); d.para(i ? setup.error : T(setup.update ? L"The version you have now stays as it is." : L"The files copied so far will be removed."), 18, 440, 326 + y, 400, a * 0.8f, 1);
            if (i) { if (button(30, L"Try again", 448, 398 + y, 184, 44, a, false)) begin(); if (button(31, setup.update ? L"Close" : L"Choose a folder", 648, 398 + y, 184, 44, a, false)) { if (setup.update) exitNow(); else { failed = false; go(WELCOME); wantScene = 0; PostMessageW(sh.wnd, MSG_FOLDER, 0, 0); } } }
            else { if (button(20, setup.update ? L"Keep updating" : L"Keep installing", 448, 398 + y, 184, 44, a, false) && ask) keep(); if (button(21, L"Stop", 648, 398 + y, 184, 44, a, false) && ask) exitNow(); }
        }
        if (up) active = 0; pressed = 0;
        sh.hand = over; { std::lock_guard<std::mutex> l(sh.lock); sh.hot = hot; }
    }

    void render()
    {
        Look k; k.a = background(scene); k.a.age = sceneAge + INK; k.two = next >= 0; if (k.two) { k.b = background(next); k.b.age = cross * INK; } k.cross = cross; k.lit = lit; k.glow = glow; k.shine = shine; k.turn = ease(turn); k.pulse = pulse; k.pulseK = 0; k.pulseX = pose.x * sh.S; k.pulseY = pose.y * sh.S; k.fade = 1 - ease(leave); k.flip = arabic;
        k.darkAll = 0.25f * aFail + 0.10f * aInstall + 0.52f * aDone; k.darkL = aInstall; k.darkB = 0.45f * aInstall; if (t < 0.35f) k.fade *= t / 0.35f;
        Surface2D& s = onBig ? *big : *small; float S = sh.S;
        { float in = phase == INSTALL ? out(span(since, 0.25f, 1.1f)) : 1, y = 24 * (1 - in); k.glass[0] = 40 * S; k.glass[1] = (548 + y) * S; k.glass[2] = 1240 * S; k.glass[3] = (690 + y) * S; k.glassK = aInstall * in; }
        k.radius = 14 * S; k.rect[2] = (float)s.w; k.rect[3] = (float)s.h;
        if (phase == LAUNCH && since > 0.7f && !onBig)
        {
            onBig = true; bigSince = since; ShowWindowAsync(sh.big, SW_SHOWNOACTIVATE); return; // the next frame is drawn there, in the same place
        }
        RECT a = {}, b = {}; float grow = 0;
        if (onBig)
        {
            GetWindowRect(sh.wnd, &a); GetWindowRect(sh.big, &b); grow = ease(span(since, (float)bigSince + 0.12f, (float)bigSince + 1.05f)); float x = (float)(a.left - b.left), y = (float)(a.top - b.top), H = (float)s.h, W = (float)s.w;
            k.rect[0] = mix(x, 0, grow); k.rect[1] = mix(y, 0, grow); k.rect[2] = mix(x + small->w, W, grow); k.rect[3] = mix(y + small->h, H, grow); k.radius *= 1 - grow;
        }
        if (warm < pics.ready && !k.two) { g->common(); g->scene(background(++warm), t, k, g->sceneB); } // the graphics card meets each picture before it is needed
        g->render(s, k, t);
        g->d2->SetTarget(s.page); g->d2->BeginDraw();
        if (!onBig) paint();
        HRESULT h = g->d2->EndDraw(); g->d2->SetTarget(nullptr); need(h, "Direct2D");
        if (k.fade < 1) g->dim(s);
        if (opt.shots) picture(s);
        need(s.chain->Present(1, 0), "present");
        if (onBig && since > bigSince + 0.1f && IsWindowVisible(sh.wnd)) ShowWindowAsync(sh.wnd, SW_HIDE);
    }

    // ------------------------------------------------ testing
    void note(const std::string& s) { log += s + "\n"; }
    void picture(Surface2D& s)
    {
        static double last = 0; if (now() - last < (phase == INSTALL ? opt.every : phase == COMPLETE && since < 3 ? 0.13 : 1.7) && !((phase == LAUNCH || (opt.fast && phase != INSTALL)) && now() - last > (opt.fast ? 0.12 : 0.3))) return; last = now(); skip = true;
        Com<ID3D11Texture2D> b, c; if (FAILED(s.chain->GetBuffer(0, __uuidof(ID3D11Texture2D), b.any()))) return; D3D11_TEXTURE2D_DESC d; b->GetDesc(&d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; d.MiscFlags = 0;
        if (FAILED(g->dev->CreateTexture2D(&d, nullptr, &c))) return; g->ctx->CopyResource(c, b); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(g->ctx->Map(c, 0, D3D11_MAP_READ, 0, &m))) return;
        wchar_t f[MAX_PATH]; swprintf(f, MAX_PATH, L"%ls\\shot-%03d-%d.bmp", opt.dir.c_str(), shot++, (int)phase); FILE* o = _wfopen(f, L"wb");
        if (o) { BITMAPFILEHEADER h = { 0x4D42, (DWORD)(54 + d.Width * d.Height * 4), 0, 0, 54 }; BITMAPINFOHEADER i = { 40, (LONG)d.Width, -(LONG)d.Height, 1, 32, BI_RGB, 0, 0, 0, 0, 0 }; fwrite(&h, 14, 1, o); fwrite(&i, 40, 1, o); for (UINT y = 0; y < d.Height; y++) fwrite((BYTE*)m.pData + y * m.RowPitch, d.Width * 4, 1, o); fclose(o); }
        g->ctx->Unmap(c, 0);
    }
    void script() // presses the buttons and checks what happens
    {
        double n = now(); auto step = [&](double wait) { testStep++; testAt = n + wait; }; if (n < testAt) return;
        if (failed && testStep < 90) { std::string e; for (wchar_t c : setup.error) e += (char)c; note("the installer says: " + e); testStep = 90; exitNow(); }
        else if (opt.turn && !turned && phase == WELCOME && since > 1.8f) { turned = true; pressed = arabic ? 60 : 61; testAt = n + 1.5; }
        else if (!opt.colour.empty() && setup.colour.empty() && phase == WELCOME && since > 1.2f) { for (int i = 0; i < COLOUR_COUNT; i++) if (opt.colour == COLOURS[i].name) pressed = 70 + i; }
        else if (testStep == 0 && setup.update && phase == WELCOME) { if (since > 4) { note(setup.state == Setup::IDLE && setup.done == 0 ? "ok    the update waits for an answer" : "FAIL  the update did not ask"); pressed = opt.stop ? 4 : 1; testStep = 7; } }
        else if (testStep == 0 && phase == WELCOME && since > 2.5f) { if (opt.turn) note(arabic == (opt.lang != L"ar") ? "ok    the language button changes the language" : "FAIL  language button"); pressed = 1; step(0.1); }
        else if (testStep == 7 && setup.update && phase == COMPLETE && since > 4) { note("ok    updated"); pressed = 15; step(0); }
        else if (testStep == 1 && opt.fast) testStep = 7;
        else if (testStep == 1 && phase == INSTALL && progress > (opt.stop ? 0.05f : 0.30f)) { pressed = 10; step(0.4); }
        else if (testStep == 2) { note(setup.paused ? "ok    pause button pauses" : "FAIL  pause button"); testDone = setup.done; step(2.5); }
        else if (testStep == 3) { note(setup.done == testDone ? "ok    nothing is written while paused" : "FAIL  still writing while paused"); pressed = 10; step(1.0); }
        else if (testStep == 4) { note(!setup.paused && setup.done > testDone ? "ok    resume goes on from there" : "FAIL  resume"); sh.send({ Event::CLOSE, 0, 0, 0, L"" }); step(1.2); }
        else if (testStep == 5) { note(ask && setup.paused ? "ok    closing asks first" : "FAIL  closing asks first"); pressed = opt.stop ? 21 : 20; step(0.5); }
        else if (testStep == 6) { note(!ask && !setup.paused ? "ok    keep installing goes on" : "FAIL  keep installing"); step(0); }
        else if (testStep == 7 && phase == COMPLETE && since > 4) { note("ok    complete"); std::string all = readFile(dataOf(setup.dir) + L"\\settings.json"), had = languageOf(all); note(settingOf(all, "Color") == opt.colour ? "ok    the launcher gets the colour" : "FAIL  the launcher's colour"); note(had == (arabic ? "Arabic" : "English") || (had.empty() && !arabic) ? "ok    the launcher gets the language" : "FAIL  the launcher's language"); pressed = 15; step(0); }
    }
    void report()
    {
        const char* names[] = { "intro", "welcome", "install", "complete", "launch" }; DEVMODEW m = {}; m.dmSize = sizeof m; EnumDisplaySettingsW(nullptr, ENUM_CURRENT_SETTINGS, &m); float period = 1000.f / std::max(30u, (unsigned)m.dmDisplayFrequency);
        for (int p = 0; p < 5; p++)
        {
            std::vector<float> v; for (size_t i = 0; i < times.size(); i++) if (timePhase[i] == p) v.push_back(times[i]); if (v.size() < 10) continue; std::sort(v.begin(), v.end()); double sum = 0; int late = 0, bad = 0; for (float x : v) { sum += x; late += x > period * 1.8f; bad += x > 16.8f; }
            char b[256]; snprintf(b, 256, "%-9s %6zu frames, average %.2f ms (%.0f per second), 99%% under %.2f, 99.9%% under %.2f, longest %.2f, missed a refresh %d, over 16.8 ms %d", names[p], v.size(), sum / v.size(), 1000 * v.size() / sum, v[v.size() * 99 / 100], v[v.size() * 999 / 1000], v.back(), late, bad); note(b);
        }
        for (auto& s : slow) { char b[64]; snprintf(b, 64, "slow frame %.1f ms at ", s.first); note(b + s.second); }
        if (const wchar_t* w = untranslated) { std::string e = "FAIL  no Arabic for: "; for (; *w; w++) e += (char)*w; note(e); }
        note(seen > 0 ? "ok    the launcher's window came up" : "FAIL  the launcher's window"); char b[64]; snprintf(b, 64, "%d game pictures", (int)pics.ready); note(b); snprintf(b, 64, "picture quality used %.2f%s", g->part, g->software ? ", no graphics card" : ""); note(b);
        FILE* o = _wfopen((opt.dir + L"\\report.txt").c_str(), L"wb"); if (o) { fwrite(log.data(), 1, log.size(), o); fclose(o); }
    }

    // Draws the asked moments to files and leaves, to judge the pictures: "3:1.5" is the third after 1.5 seconds, "3>0.4" is 40% on the way from it to the next
    void moments()
    {
        for (double e = now() + 20; pics.ready < POSTER_COUNT && now() < e;) Sleep(5);
        go(INSTALL); dt = 0.05f; for (int i = 0; i < 120; i++) { advance(); since = 10; scene = 1; next = wantScene = -1; sceneAge = 0; feature = 0; }
        opt.shots = true; opt.every = 0; progress = 0.46f; const wchar_t* p = opt.look.c_str(); WaitForSingleObjectEx(small->ready, 200, TRUE);
        while (*p)
        {
            wchar_t* q; int n = wcstol(p, &q, 10); bool on = *q == L'>'; float v = wcstof(q + 1, &q); if (n < 1 || n > POSTER_COUNT) return;
            scene = n; next = on ? n % POSTER_COUNT + 1 : -1; cross = on ? v : 0; sceneAge = on ? 2.4f : v - INK; t = 100 + (on ? (n + 1) * 4.5f + v * INK : n * 4.5f + v); flow = t; feature = n % FEATURE_COUNT; std::copy(POSTERS[(on ? next : n) - 1].tone, POSTERS[(on ? next : n) - 1].tone + 3, tone);
            render(); WaitForSingleObjectEx(small->ready, 200, TRUE); p = *q == L',' ? q + 1 : q; if (p == q && *p) return;
        }
    }

    // ------------------------------------------------ the loop
    void build()
    {
        pics.end(); warm = 0; live.reset(); pen.reset(); small.reset(); big.reset(); g.reset(); RECT a, b; GetClientRect(sh.wnd, &a); GetClientRect(sh.big, &b);
        float part = g ? g->part : 1; g.reset(new Gfx(a.right, a.bottom, !opt.nocard)); (void)part; small.reset(new Surface2D); big.reset(new Surface2D); g->attach(*small, sh.wnd, a.right, a.bottom); g->attach(*big, sh.big, b.right, b.bottom); pen.reset(new Pen(*g, sh.S)); live.reset(new Live(*g));
        // Draw every scene and all text once now, so the graphics card has met everything before it is needed
        Look k; k.pulseK = 0.5f; k.rect[2] = (float)a.right; k.rect[3] = (float)a.bottom; g->render(*small, k, 1); g->render(*big, k, 1); g->scene(Shown(), 1, k, g->sceneA); Shown q; q.view = g->sceneB.s; q.w = a.right; q.h = a.bottom; // the silk alone, then with a picture
        k.a = q; k.two = true; k.cross = 0.5f; k.glassK = 1; k.pulseK = 0.5f; k.rect[2] = (float)a.right; k.rect[3] = (float)a.bottom; g->render(*small, k, 1); g->render(*big, k, 1);
        g->d2->SetTarget(small->page); g->d2->BeginDraw(); pen->home();
        bool now_ = arabic;
        for (bool ar : { !now_, now_ }) // both languages, so changing it is smooth too
        {
            arabic = pen->rtl = ar; pen->home(); for (const Feature& f : FEATURES) { pen->text(f.icon, 30, false, 0, 0, 0.01f, 0, L"Segoe MDL2 Assets"); pen->text(T(f.title), 42, true, 0, 0, 0.01f); pen->para(T(f.text), 19, 0, 0, 560, 0.01f); }
            pen->text(T(L"All your games in one place"), 22, false, 0, 0, 0.01f, 1); pen->text(T(L"Get started"), 22, true, 0, 0, 0.01f, 1); pen->text(T(L"Desktop shortcut"), 16, false, 0, 0, 0.01f); pen->text(T(L"Installing G-Port"), 20, true, 0, 0, 0.01f); for (const wchar_t* w : { L"Pause", L"Resume", L"Install at full speed" }) pen->text(T(w), 17, true, 0, 0, 0.01f);
        }
        pen->text(L"0123456789%", 46, true, 0, 0, 0.01f); pen->text(L"0123456789.% MB/s of seconds left", 16, false, 0, 0, 0.01f); pen->bar(0.5f, 1, 0, 0.01f, tone); for (float q : { 0.5f, 1.5f, 2.2f, 3.0f }) { live->mark(300, 300, 172 * sh.S, q, 0.01f); live->name(300, 300, 95 * sh.S, q, 0.01f); live->name(300, 300, 95 * sh.S, q, 1); } pen->home(); g->d2->EndDraw(); g->d2->SetTarget(nullptr);
        for (Surface2D* s : { small.get(), big.get() }) { const float none[4] = {}; g->ctx->ClearRenderTargetView(s->back, none); s->chain->Present(0, 0); } g->ctx->Flush(); if (!opt.bare) pics.begin(g->dev);
    }
    void loop()
    {
        SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_ABOVE_NORMAL); CoInitializeEx(nullptr, COINIT_MULTITHREADED); int broken = 0;
        try { build(); } catch (const Fail& f) { wchar_t b[200]; swprintf(b, 200, T(L"This PC could not show the installer (%hs, 0x%08lX).\n\nUpdate the graphics driver and try again."), f.what, (unsigned long)f.hr); sh.fail = b; PostMessageW(sh.wnd, MSG_FAIL, 0, 0); return; }
        if (!opt.look.empty()) { try { moments(); } catch (const Fail&) {} PostMessageW(sh.wnd, MSG_END, 0, 0); return; }
        PostMessageW(sh.wnd, MSG_SHOW, 0, 0); while (!IsWindowVisible(sh.wnd) && !sh.quit) Sleep(1);
        double last = now(); float even = 0; int heavy = 0;
        while (!sh.quit)
        {
            if (IsIconic(sh.wnd) && !onBig) { Sleep(40); input(); dt = std::min(0.1f, (float)(now() - last)); last = now(); advance(); samples.clear(); continue; }
            WaitForSingleObjectEx((onBig ? big : small)->ready, 200, TRUE);
            double n = now(); float real = (float)(n - last); last = n;
            if (even == 0) even = std::min(real, 0.02f); near_(even, std::min(real, 0.05f), 9, 0.016f); dt = fabsf(real - even) < 0.004f ? even : std::min(real, 0.05f); // steady steps make steady movement
            if (skip) skip = false; else if (opt.test && t > 0.1f) { times.push_back(real * 1000); timePhase.push_back(phase); if (real > 0.0168f && slow.size() < 40) { char b[80]; snprintf(b, 80, "phase %d, %.2f s, scene %d>%d", (int)phase, since, scene, next); slow.push_back({ real * 1000, b }); } }
            heavy = !opt.shots && t > 1 && even > 1 / 52.f ? heavy + 1 : 0; if (heavy > 40 && g->part > 0.5f) { g->part = std::max(0.5f, g->part - 0.17f); heavy = 0; } // a slow graphics card gets a softer picture rather than a jerky one
            try { input(); if (opt.test) script(); advance(); render(); broken = 0; }
            catch (const Fail& f) // the graphics driver restarted: make everything again
            {
                if (++broken > 3) { sh.fail = T(L"The graphics driver stopped working. Restart the PC and run the installer again."); PostMessageW(sh.wnd, MSG_FAIL, 0, 0); return; }
                Sleep(300); try { build(); } catch (const Fail&) {} last = now();
            }
        }
        if (opt.test) report();
        PostMessageW(sh.wnd, MSG_END, 0, 0);
    }
};
static App* app;

// ---------------------------------------------------------------- the window
static void chooseFolder(HWND w)
{
    IFileOpenDialog* d = nullptr; if (FAILED(CoCreateInstance(CLSID_FileOpenDialog, nullptr, CLSCTX_INPROC_SERVER, IID_IFileOpenDialog, (void**)&d))) return;
    DWORD o; d->GetOptions(&o); d->SetOptions(o | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM); d->SetTitle(T(L"Choose where to install G-Port")); d->SetOkButtonLabel(T(L"Install here")); IShellItem* i = nullptr; PWSTR p = nullptr;
    if (SUCCEEDED(d->Show(w)) && SUCCEEDED(d->GetResult(&i)))
    {
        if (SUCCEEDED(i->GetDisplayName(SIGDN_FILESYSPATH, &p)))
        {
            std::wstring s = p; CoTaskMemFree(p); while (!s.empty() && s.back() == L'\\') s.pop_back(); size_t at = s.find_last_of(L'\\'); std::wstring name = at == std::wstring::npos ? L"" : s.substr(at + 1);
            if (lstrcmpiW(name.c_str(), L"G-Port") && !exists(s + L"\\G-Port.exe")) s += L"\\G-Port"; // never loose files in someone's folder
            sh.send({ Event::FOLDER, 0, 0, 0, s });
        }
        i->Release();
    }
    d->Release();
}
static LRESULT CALLBACK proc(HWND w, UINT m, WPARAM a, LPARAM l)
{
    if (w == sh.big && m != WM_NCHITTEST) { if (m == WM_SETCURSOR) { SetCursor(LoadCursorW(nullptr, IDC_ARROW)); return TRUE; } if (m == WM_MOUSEACTIVATE) return MA_NOACTIVATE; return DefWindowProcW(w, m, a, l); }
    float x = GET_X_LPARAM(l) / sh.S, y = GET_Y_LPARAM(l) / sh.S;
    switch (m)
    {
    case WM_MOUSEMOVE: { sh.mx = GET_X_LPARAM(l); sh.my = GET_Y_LPARAM(l); TRACKMOUSEEVENT e = { sizeof e, TME_LEAVE, w, 0 }; TrackMouseEvent(&e); return 0; }
    case WM_MOUSELEAVE: sh.mx = -999; sh.my = -999; return 0;
    case WM_LBUTTONDOWN:
    {
        bool on = false; POINT p = { GET_X_LPARAM(l), GET_Y_LPARAM(l) }; { std::lock_guard<std::mutex> g(sh.lock); for (RECT& r : sh.hot) on |= PtInRect(&r, p) != 0; }
        sh.send({ Event::DOWN, x, y, 0, L"" }); if (on) SetCapture(w); else { sh.send({ Event::UP, x, y, 0, L"" }); ReleaseCapture(); SendMessageW(w, WM_NCLBUTTONDOWN, HTCAPTION, 0); } return 0;
    }
    case WM_LBUTTONUP: ReleaseCapture(); sh.send({ Event::UP, x, y, 0, L"" }); return 0;
    case WM_KEYDOWN: if (!(l & (1 << 30))) sh.send({ Event::KEY, 0, 0, (int)a, L"" }); return 0;
    case WM_SETCURSOR: if (LOWORD(l) == HTCLIENT) { SetCursor(LoadCursorW(nullptr, sh.hand ? IDC_HAND : IDC_ARROW)); return TRUE; } break;
    case WM_CLOSE: sh.send({ Event::CLOSE, 0, 0, 0, L"" }); return 0;
    case WM_ERASEBKGND: return 1;
    case WM_DPICHANGED: return 0; // keeps its size; everything was made for it
    case MSG_SHOW: ShowWindow(w, SW_SHOW); SetForegroundWindow(w); return 0;
    case MSG_FOLDER: chooseFolder(w); return 0;
    case MSG_FAIL: MessageBoxW(nullptr, sh.fail.c_str(), L"G-Port", MB_ICONERROR | MB_SETFOREGROUND | boxSide()); PostQuitMessage(1); return 0;
    case MSG_END: PostQuitMessage(0); return 0;
    case WM_QUERYENDSESSION: return TRUE;
    }
    return DefWindowProcW(w, m, a, l);
}

int WINAPI wWinMain(HINSTANCE inst, HINSTANCE, PWSTR, int)
{
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    int n; PWSTR* a = CommandLineToArgvW(GetCommandLineW(), &n);
    for (int i = 1; i < n; i++) { if (!lstrcmpW(a[i], L"--lang") && i + 1 < n) opt.lang = a[++i]; else if (!lstrcmpW(a[i], L"--turn")) opt.turn = true; else if (!lstrcmpW(a[i], L"--selftest") && i + 1 < n) { opt.test = true; opt.dir = a[++i]; } else if (!lstrcmpW(a[i], L"--shots")) opt.shots = true; else if (!lstrcmpW(a[i], L"--every") && i + 1 < n) opt.every = _wtof(a[++i]); else if (!lstrcmpW(a[i], L"--look") && i + 1 < n) opt.look = a[++i]; else if (!lstrcmpW(a[i], L"--fast")) opt.fast = true; else if (!lstrcmpW(a[i], L"--stop")) opt.stop = true; else if (!lstrcmpW(a[i], L"--nopictures")) opt.bare = true; else if (!lstrcmpW(a[i], L"--nocard")) opt.nocard = true; else if (!lstrcmpW(a[i], L"--quiet")) opt.quiet = true; else if (!lstrcmpW(a[i], L"--color") && i + 1 < n) { for (PWSTR c = a[++i]; *c; c++) opt.colour += (char)*c; } }
    HANDLE one = CreateMutexW(nullptr, TRUE, opt.test ? L"GPortSetup.Test" : L"GPortSetup.Single"); if (one && GetLastError() == ERROR_ALREADY_EXISTS) { if (HWND w = FindWindowW(L"GPortSetup", nullptr)) { ShowWindow(w, SW_RESTORE); SetForegroundWindow(w); } return 0; }

    arabic = PRIMARYLANGID(GetUserDefaultUILanguage()) == LANG_ARABIC; // until the user picks one
    App show; app = &show; Setup& s = show.setup;
    if (!s.pack.open()) { MessageBoxW(nullptr, T(L"This setup file is damaged. Get a new copy of it."), L"G-Port", MB_ICONERROR | boxSide()); return 1; }
    s.startMenu = folder(FOLDERID_Programs); s.desktop = folder(FOLDERID_Desktop); s.dir = folder(FOLDERID_UserProgramFiles) + L"\\G-Port";
    if (opt.test) { SetEnvironmentVariableW(L"GPORT_DATA", (opt.dir + L"\\home\\data").c_str()); s.dir = opt.dir + L"\\app"; s.startMenu = opt.dir + L"\\start"; s.desktop = opt.dir + L"\\desktop"; s.regKey = L"Software\\G-Port-setup-test"; SHCreateDirectoryExW(nullptr, s.startMenu.c_str(), nullptr); SHCreateDirectoryExW(nullptr, s.desktop.c_str(), nullptr); }
    else { wchar_t p[MAX_PATH]; DWORD z = sizeof p; if (!RegGetValueW(HKEY_CURRENT_USER, s.regKey.c_str(), L"InstallLocation", RRF_RT_REG_SZ, nullptr, p, &z) && exists(std::wstring(p) + L"\\G-Port.exe")) s.dir = p; } // an update goes where G-Port already is
    { wchar_t p[64]; DWORD z = sizeof p; if (exists(s.dir + L"\\G-Port.exe") && !RegGetValueW(HKEY_CURRENT_USER, s.regKey.c_str(), L"DisplayVersion", RRF_RT_REG_SZ, nullptr, p, &z)) s.old = p; }
    s.update = !s.old.empty() && compareVersions(s.old, GPORT_VERSION) < 0; s.total = s.pack.total; if (s.update) s.wantDesktop = exists(s.desktop + L"\\G-Port.lnk"); // a shortcut that was thrown away stays away
    { std::string all = readFile(dataOf(s.dir) + L"\\settings.json"), had = languageOf(all), dye = settingOf(all, "Color"); if (dye.empty()) dye = settingOf(all, "Theme"); // up to 3.9.2 the colour was a theme
        for (int i = 0; i < COLOUR_COUNT; i++) if (dye == COLOURS[i].name) show.colour = i; show.glow = COLOURS[show.colour].glow; show.shine = COLOURS[show.colour].shine; show.picked[show.colour] = 1;
        if (!had.empty()) arabic = had == "Arabic"; if (!opt.lang.empty()) arabic = opt.lang == L"ar"; show.wantArabic = arabic; show.tongue = arabic ? 1.f : 0.f; } // and keeps its language

    // "--quiet": no window, no sound, no question, and G-Port is not opened afterwards. The same version is put in order; a newer one is left alone.
    // Ends with 0 when it is done, 2 when it could not be, 3 when a newer G-Port is here.
    if (opt.quiet)
    {
        if (!s.old.empty() && compareVersions(s.old, GPORT_VERSION) > 0) return 3;
        if (!s.old.empty()) { s.update = true; s.wantDesktop = exists(s.desktop + L"\\G-Port.lnk"); }
        s.fast = true; s.begin(); while (s.state == Setup::RUNNING) Sleep(20);
        return s.state == Setup::DONE ? 0 : 2;
    }

    WNDCLASSEXW c = { sizeof c }; c.lpfnWndProc = proc; c.hInstance = inst; c.hIcon = LoadIconW(inst, MAKEINTRESOURCEW(1)); c.lpszClassName = L"GPortSetup"; RegisterClassExW(&c); c.lpszClassName = L"GPortSetupFull"; RegisterClassExW(&c);
    POINT at; GetCursorPos(&at); HMONITOR mon = MonitorFromPoint(at, MONITOR_DEFAULTTOPRIMARY); MONITORINFO mi = { sizeof mi }; GetMonitorInfoW(mon, &mi); int ww = mi.rcWork.right - mi.rcWork.left, wh = mi.rcWork.bottom - mi.rcWork.top;
    HWND probe = CreateWindowExW(0, L"GPortSetupFull", L"", WS_POPUP, mi.rcWork.left + ww / 2, mi.rcWork.top + wh / 2, 1, 1, nullptr, nullptr, inst, nullptr); float dpi = GetDpiForWindow(probe) / 96.f; DestroyWindow(probe);
    sh.S = std::min(dpi, std::min(ww * 0.96f / LW, wh * 0.94f / LH)); int W = (int)(LW * sh.S), H = (int)(LH * sh.S);
    sh.wnd = CreateWindowExW(WS_EX_NOREDIRECTIONBITMAP | WS_EX_APPWINDOW, L"GPortSetup", L"G-Port setup", WS_POPUP | WS_MINIMIZEBOX | WS_SYSMENU, mi.rcWork.left + (ww - W) / 2, mi.rcWork.top + (wh - H) / 2, W, H, nullptr, nullptr, inst, nullptr);
    MONITORINFO pm = { sizeof pm }; GetMonitorInfoW(MonitorFromPoint({ 0, 0 }, MONITOR_DEFAULTTOPRIMARY), &pm); // the launcher opens on the main screen
    sh.big = CreateWindowExW(WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, L"GPortSetupFull", L"", WS_POPUP, pm.rcMonitor.left, pm.rcMonitor.top, pm.rcMonitor.right - pm.rcMonitor.left, pm.rcMonitor.bottom - pm.rcMonitor.top, nullptr, nullptr, inst, nullptr);

    std::thread draw([&] { show.loop(); });
    MSG m; while (GetMessageW(&m, nullptr, 0, 0) > 0) { TranslateMessage(&m); DispatchMessageW(&m); }
    sh.quit = true; draw.join(); s.cancel(); return (int)m.wParam;
}
