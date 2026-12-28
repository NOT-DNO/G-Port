// The living logo and name of the launcher's welcome screen (GVaultLauncher\src\Welcome\LiveMark.cs), drawn here the same way:
// the same shapes, colours, path and times. Change one, change the other.
#pragma once
#include "gfx.h"
#include <d2d1effects.h>

const float MARK_RUNS = 2.6f, MARK_LETTERS = 1.05f; // seconds the ball runs, and when the letters begin
const float MARK_LEFT = 99, MARK_TOP = 76, MARK_WIDE = 1012, MARK_HIGH = 665; // where the mark sits in its own units
const float MARK_NAME = 82 / 148.f; // size of the name's letters to one height of the mark; the name begins right under it
const int NAME_LETTERS = 6;
const GUID LIVE_BLUR = { 0x1feb6d69, 0x2fe6, 0x4ac9, { 0x8c, 0x58, 0x1d, 0x7f, 0x93, 0xe7, 0xa6, 0xa5 } }, LIVE_SHADOW = { 0xc67ea361, 0x1863, 0x4e69, { 0x89, 0xdb, 0x69, 0x5d, 0x3e, 0x9a, 0x5b, 0x6b } };

struct Live
{
    typedef D2D1::Matrix3x2F M;
    Gfx& g; Com<ID2D1PathGeometry> orbit; Com<ID2D1LinearGradientBrush> metal, silver, light; Com<ID2D1RadialGradientBrush> ball, halo;
    Com<ID2D1TransformedGeometry> letter[NAME_LETTERS]; Com<ID2D1Effect> blur, shadow; float nameW = 0, baseline = 0; // for letters of size 82

    Live(Gfx& gfx) : g(gfx)
    {
        auto stops = [&](std::initializer_list<D2D1_GRADIENT_STOP> l, D2D1_EXTEND_MODE m = D2D1_EXTEND_MODE_CLAMP) { Com<ID2D1GradientStopCollection> c; need(g.d2->CreateGradientStopCollection(l.begin(), (UINT)l.size(), D2D1_GAMMA_2_2, m, &c), "gradient"); return c; };
        auto grey = [](float v) { return D2D1::ColorF(v / 255, v / 255, std::min(255.f, v + 2) / 255); }; auto white = [](float a) { return D2D1::ColorF(1, 1, 1, a); };
        need(g.d2f->CreatePathGeometry(&orbit), "shape");
        {
            Com<ID2D1GeometrySink> k; need(orbit->Open(&k), "shape"); k->BeginFigure({ OUTER[0].x, OUTER[0].y }, D2D1_FIGURE_BEGIN_FILLED);
            auto run = [&](const P2* p, int n) { for (int i = 1; i + 2 < n; i += 3) k->AddBezier({ { p[i].x, p[i].y }, { p[i + 1].x, p[i + 1].y }, { p[i + 2].x, p[i + 2].y } }); };
            run(OUTER, sizeof OUTER / sizeof *OUTER); run(INNER, sizeof INNER / sizeof *INNER); k->EndFigure(D2D1_FIGURE_END_CLOSED); need(k->Close(), "shape");
        }
        // It goes around without a seam: it ends in the colour it begins with
        need(g.d2->CreateLinearGradientBrush(D2D1::LinearGradientBrushProperties({ 130, 760 }, { 1130, 170 }), stops({ { 0, grey(200) }, { 0.13f, grey(255) }, { 0.32f, grey(226) }, { 0.5f, grey(184) }, { 0.68f, grey(246) }, { 0.86f, grey(255) }, { 1, grey(200) } }, D2D1_EXTEND_MODE_WRAP), &metal), "gradient");
        need(g.d2->CreateRadialGradientBrush(D2D1::RadialGradientBrushProperties({ -13.92f, -45.24f }, { -6.96f, -6.96f }, 142.68f, 142.68f), stops({ { 0, grey(255) }, { 0.25f, grey(226) }, { 0.6f, grey(168) }, { 1, grey(112) } }), &ball), "gradient");
        need(g.d2->CreateRadialGradientBrush(D2D1::RadialGradientBrushProperties({ 0, 0 }, { 0, 0 }, 210, 210), stops({ { 0, white(150 / 255.f) }, { 1, white(0) } }), &halo), "gradient");
        need(g.d2->CreateEffect(LIVE_BLUR, &blur), "effect"); need(g.d2->CreateEffect(LIVE_SHADOW, &shadow), "effect");
        shadow->SetValue(D2D1_SHADOW_PROP_COLOR, D2D1_VECTOR_4F{ 1, 1, 1, 0.28f });

        const wchar_t* text = L"G-Port"; const float em = 82; Com<IDWriteTextFormat> f; Com<IDWriteTextLayout> l; Com<IDWriteFontCollection> fc; Com<IDWriteFontFamily> fam; Com<IDWriteFont> font; Com<IDWriteFontFace> face; UINT32 at = 0; BOOL has = FALSE;
        need(g.dw->GetSystemFontCollection(&fc), "font"); fc->FindFamilyName(L"Segoe UI", &at, &has); need(fc->GetFontFamily(has ? at : 0, &fam), "font");
        need(fam->GetFirstMatchingFont(DWRITE_FONT_WEIGHT_SEMI_BOLD, DWRITE_FONT_STRETCH_NORMAL, DWRITE_FONT_STYLE_NORMAL, &font), "font"); need(font->CreateFontFace(&face), "font");
        need(g.dw->CreateTextFormat(L"Segoe UI", nullptr, DWRITE_FONT_WEIGHT_SEMI_BOLD, DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, em, L"en-us", &f), "font"); need(g.dw->CreateTextLayout(text, NAME_LETTERS, f, 4000, 400, &l), "text");
        DWRITE_TEXT_METRICS tm; l->GetMetrics(&tm); nameW = tm.widthIncludingTrailingWhitespace; DWRITE_LINE_METRICS lm; UINT32 lines; l->GetLineMetrics(&lm, 1, &lines); baseline = lm.baseline;
        for (int i = 0; i < NAME_LETTERS; i++)
        {
            float x = 0, y = 0; DWRITE_HIT_TEST_METRICS hm; l->HitTestTextPosition(i, FALSE, &x, &y, &hm); UINT32 c = text[i]; UINT16 glyph = 0; face->GetGlyphIndices(&c, 1, &glyph);
            Com<ID2D1PathGeometry> p; Com<ID2D1GeometrySink> k; need(g.d2f->CreatePathGeometry(&p), "shape"); need(p->Open(&k), "shape"); need(face->GetGlyphRunOutline(em, &glyph, nullptr, nullptr, 1, FALSE, FALSE, k), "letters"); need(k->Close(), "shape");
            need(g.d2f->CreateTransformedGeometry(p, M::Translation(x, baseline), &letter[i]), "shape");
        }
        need(g.d2->CreateLinearGradientBrush(D2D1::LinearGradientBrushProperties({ 0, baseline - em * 0.72f }, { 0, baseline }), stops({ { 0, white(1) }, { 1, D2D1::ColorF(156 / 255.f, 160 / 255.f, 168 / 255.f) } }), &silver), "gradient");
        need(g.d2->CreateLinearGradientBrush(D2D1::LinearGradientBrushProperties({ -150, 0 }, { 0, 46 }), stops({ { 0, white(0) }, { 0.5f, white(1) }, { 1, white(0) } }), &light), "gradient");
    }

    static float smooth(float x) { x = clamp01(x); return x * x * (3 - 2 * x); }
    static float settle(float x) { return 1 - powf(1 - clamp01(x), 3); }
    static D2D1_POINT_2F arm(float degrees, float far_) // from the middle of the orbit to a point on it
    {
        static const float C = cosf(-28.5f * PI / 180), S = sinf(-28.5f * PI / 180); float a = degrees * PI / 180, x = 514 * far_ * cosf(a), y = 165 * far_ * sinf(a); return { x * C - y * S, x * S + y * C };
    }
    static float way(float u) // how much of its way the ball has run: slow away, steady around, slow into the middle
    {
        const float a = 0.22f, b = 0.5f, speed = 1 / (1 - a / 2 - b / 2); return u < a ? speed * u * u / (2 * a) : u < 1 - b ? speed * (u - a / 2) : 1 - speed * (1 - u) * (1 - u) / (2 * b);
    }
    static float across(float x) // a curve from 0 to 1 with the handles (0.4, 0) and (0.6, 1)
    {
        float s = x; for (int i = 0; i < 6; i++) { float q = 1 - s, d = 3 * q * q * 0.4f + 6 * q * s * 0.2f + 3 * s * s * 0.4f; s = clamp01(s - (3 * q * q * s * 0.4f + 3 * q * s * s * 0.6f + s * s * s - x) / std::max(d, 1e-3f)); } return s * s * (3 - 2 * s);
    }
    // Draws into a list of its own, which can then be blurred
    template <class F> Com<ID2D1CommandList> list(F draw)
    {
        Com<ID2D1CommandList> l; Com<ID2D1Image> was; need(g.d2->CreateCommandList(&l), "list"); g.d2->GetTarget(&was); g.d2->SetTarget(l); draw(); g.d2->SetTarget(was); need(l->Close(), "list"); return l;
    }
    void show(ID2D1Effect* e) { Com<ID2D1Image> i; e->GetOutput(&i); g.d2->SetTransform(M::Identity()); g.d2->DrawImage(i); }
    void fade(float a) { g.d2->SetTransform(M::Identity()); g.d2->PushLayer(D2D1::LayerParameters1(D2D1::InfiniteRect(), nullptr, D2D1_ANTIALIAS_MODE_PER_PRIMITIVE, M::Identity(), a), nullptr); }

    // Its middle and height in pixels; time: seconds since it began
    void mark(float cx, float cy, float high, float time, float a)
    {
        if (a < 0.004f || time <= 0) return;
        const float TURN = 360, FALL = 235, FIRST = -109; const D2D1_POINT_2F middle = { 592, 396 }, home = { 620, 384 };
        float u = clamp01(time / MARK_RUNS), t = std::max(0.f, time - MARK_RUNS), angle = way(u) * (TURN + FALL), fall = smooth((angle - TURN) / FALL), k = high / MARK_HIGH;
        M base = M::Scale(k, k) * M::Translation(cx - (MARK_LEFT + MARK_WIDE / 2) * k, cy - (MARK_TOP + MARK_HIGH / 2) * k);
        Com<ID2D1PathGeometry> wedge;
        if (angle < TURN)
        {
            Com<ID2D1GeometrySink> s; need(g.d2f->CreatePathGeometry(&wedge), "shape"); need(wedge->Open(&s), "shape"); s->BeginFigure(middle, D2D1_FIGURE_BEGIN_FILLED); int parts = 1 + (int)(angle / 6);
            for (int i = 0; i <= parts; i++) { D2D1_POINT_2F p = arm(FIRST + angle * i / parts, 2.2f); s->AddLine({ middle.x + p.x, middle.y + p.y }); } s->EndFigure(D2D1_FIGURE_END_CLOSED); need(s->Close(), "shape");
        }
        Com<ID2D1CommandList> l = list([&]
        {
            g.d2->SetTransform(base); if (wedge) g.d2->PushLayer(D2D1::LayerParameters1(D2D1::InfiniteRect(), wedge), nullptr);
            float turn = fmodf(time, 11) / 11; metal->SetTransform(M::Translation(1000 * turn, -590 * turn)); g.d2->FillGeometry(orbit, metal); if (wedge) g.d2->PopLayer();
            D2D1_POINT_2F p = arm(FIRST + angle, 1 - fall); float soft = smooth(t / 3), size = 0.42f + 0.58f * fall, seen = smooth(u / 0.08f);
            g.d2->SetTransform(M::Scale(size, size) * M::Translation(middle.x + (home.x - middle.x) * fall + p.x + 15 * soft * sinf(t * 0.9f), middle.y + (home.y - middle.y) * fall + p.y + 11 * soft * sinf(t * 1.27f)) * base);
            if (fall < 1) { halo->SetOpacity(seen * (1 - fall)); g.d2->FillEllipse({ { 0, 0 }, 210, 210 }, halo); } ball->SetOpacity(seen); g.d2->FillEllipse({ { 0, 0 }, 87, 87 }, ball);
        });
        if (a < 1) fade(a);
        shadow->SetInput(0, l); shadow->SetValue(D2D1_SHADOW_PROP_BLUR_STANDARD_DEVIATION, 8 * high / 148); show(shadow); g.d2->DrawImage(l); shadow->SetInput(0, nullptr);
        if (a < 1) g.d2->PopLayer();
    }
    // The middle and top of the line, and the size of the letters, in pixels; time: seconds since the mark began
    void name(float cx, float top, float size, float time, float a)
    {
        if (a < 0.004f || time <= MARK_LETTERS) return;
        float k = size / 82; M base = M::Scale(k, k) * M::Translation(cx - nameW / 2 * k, top); if (a < 1) fade(a);
        for (int i = 0; i < NAME_LETTERS; i++)
        {
            float q = time - MARK_LETTERS - i * 0.085f; if (q <= 0) break; float soft = 16 * (1 - settle(q / 0.7f)) / 3 * k; M at = M::Translation(0, 46 * (1 - settle(q / 0.9f))) * base; silver->SetOpacity(settle(q / 0.62f));
            if (soft < 0.12f || a < 1) { g.d2->SetTransform(at); g.d2->FillGeometry(letter[i], silver); continue; }
            Com<ID2D1CommandList> l = list([&] { g.d2->SetTransform(at); g.d2->FillGeometry(letter[i], silver); });
            blur->SetInput(0, l); blur->SetValue(D2D1_GAUSSIANBLUR_PROP_STANDARD_DEVIATION, soft); show(blur); blur->SetInput(0, nullptr);
        }
        float q = time - MARK_LETTERS - 1.5f; if (q > 0) { q = fmodf(q, 6.5f) / 1.8f; if (q < 1) { light->SetTransform(M::Translation(across(q) * (nameW + 190), 0)); g.d2->SetTransform(base); for (auto& l : letter) g.d2->FillGeometry(l, light); } } // light passes over them, then rests
        g.d2->SetTransform(M::Identity()); if (a < 1) g.d2->PopLayer();
    }
};
