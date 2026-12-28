// Backgrounds while installing: ten games, one for each platform. The pictures are packed into the installer, so every PC shows the same ones.
// Each has a shader of its own in posters.hlsl that makes it move. The first has a map beside it (png) that says how near its parts are.
// The others come in two layers, made by tools\Cutouts.cs: the hero, and the background with the hero taken out and the hole filled.
// The files are cut to what is seen, and packed in the order of their names.
#pragma once
#include "gfx.h"
#include <wincodec.h>
#include <thread>
#include <atomic>
#include <vector>
#include <algorithm>

struct Poster { const wchar_t *game, *platform; float tone[3]; }; // tone: the colour of the bar while it is shown
const Poster POSTERS[] = {
    { L"Elden Ring", L"Steam", { 1.00f, 0.70f, 0.28f } },
    { L"Fortnite", L"Epic Games", { 1.00f, 0.45f, 0.72f } },
    { L"Cyberpunk 2077", L"GOG", { 0.98f, 0.93f, 0.10f } },
    { L"Assassin's Creed Shadows", L"Ubisoft", { 1.00f, 0.24f, 0.20f } },
    { L"Battlefield 6", L"EA", { 0.62f, 0.55f, 1.00f } },
    { L"Diablo IV", L"Battle.net", { 1.00f, 0.16f, 0.12f } },
    { L"Halo Infinite", L"Xbox", { 0.42f, 0.80f, 1.00f } },
    { L"God of War Ragnar\x00F6k", L"PlayStation", { 0.50f, 0.74f, 1.00f } },
    { L"Zelda: Tears of the Kingdom", L"Nintendo", { 0.22f, 0.95f, 0.78f } },
    { L"Sonic Frontiers", L"Sega", { 0.20f, 0.52f, 1.00f } },
};
static_assert(sizeof POSTERS / sizeof *POSTERS == POSTER_COUNT, "each picture has a shader");

struct Pictures
{
    static const int MOST = sizeof POSTERS / sizeof *POSTERS;
    typedef std::vector<std::vector<BYTE>> Levels;
    struct One { Levels level, under; int w = 0, h = 0, bw = 0, bh = 0; Com<ID3D11ShaderResourceView> view, map, back; std::vector<BYTE> near_; int mw = 0, mh = 0; } pic[MOST];
    std::atomic<int> ready{ 0 }; std::atomic<bool> stop{ false }; std::thread work;

    ~Pictures() { end(); }
    void end() { stop = true; if (work.joinable()) work.join(); stop = false; }
    // Unpacking and sending to the graphics card both happen beside the drawing
    void begin(ID3D11Device* dev)
    {
        end(); ready = 0; Com<ID3D11Device> d; d.p = dev; dev->AddRef();
        work = std::thread([this, d]
        {
            SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_BELOW_NORMAL); HRESULT co = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
            {
                Com<IWICImagingFactory> f; CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, __uuidof(IWICImagingFactory), f.any());
                for (int i = 0; i < MOST && !stop; i++)
                {
                    One& o = pic[i]; if (!f || !load(f, i + 1, o) || !loadMap(f, i + 1, o) || !loadBack(f, i + 1, o) || !send(o, d)) break;
                    Levels().swap(o.level); Levels().swap(o.under); std::vector<BYTE>().swap(o.near_); // the graphics card has them now
                    ready = i + 1;
                }
            }
            if (SUCCEEDED(co)) CoUninitialize();
        });
    }

private:
    static bool open(IWICImagingFactory* f, const std::wstring& name, REFWICPixelFormatGUID as, Com<IWICFormatConverter>& c, UINT& w, UINT& h)
    {
        HRSRC r = FindResourceW(nullptr, name.c_str(), RT_RCDATA); if (!r) return false; Com<IWICStream> m; Com<IWICBitmapDecoder> d; Com<IWICBitmapFrameDecode> s;
        if (FAILED(f->CreateStream(&m)) || FAILED(m->InitializeFromMemory((BYTE*)LockResource(LoadResource(nullptr, r)), SizeofResource(nullptr, r)))) return false;
        if (FAILED(f->CreateDecoderFromStream(m, nullptr, WICDecodeMetadataCacheOnDemand, &d)) || FAILED(d->GetFrame(0, &s)) || FAILED(s->GetSize(&w, &h)) || w < 2 || h < 2 || w > 8192 || h > 8192) return false;
        return SUCCEEDED(f->CreateFormatConverter(&c)) && SUCCEEDED(c->Initialize(s, as, WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom));
    }
    static bool loadMap(IWICImagingFactory* f, int n, One& o)
    {
        Com<IWICFormatConverter> c; UINT w = 0, h = 0; if (!open(f, L"MAP" + std::to_wstring(n), GUID_WICPixelFormat8bppGray, c, w, h)) return false;
        o.mw = w; o.mh = h; o.near_.resize((size_t)w * h); return SUCCEEDED(c->CopyPixels(nullptr, w, (UINT)o.near_.size(), o.near_.data()));
    }
    static bool load(IWICImagingFactory* f, int n, One& o)
    {
        Com<IWICFormatConverter> c; UINT w = 0, h = 0; if (!open(f, L"ART" + std::to_wstring(n), GUID_WICPixelFormat32bppBGRA, c, w, h)) return false;
        o.w = w; o.h = h; o.level.clear(); o.level.emplace_back((size_t)w * h * 4); if (FAILED(c->CopyPixels(nullptr, w * 4, (UINT)o.level[0].size(), o.level[0].data()))) return false;
        smaller(o.level, w, h); return true;
    }
    static bool loadBack(IWICImagingFactory* f, int n, One& o) // the background, with the hero's outline in its alpha
    {
        std::wstring k = std::to_wstring(n); if (!FindResourceW(nullptr, (L"BACK" + k).c_str(), RT_RCDATA)) return true; // this one has a single layer
        Com<IWICFormatConverter> c, a; UINT w = 0, h = 0, aw = 0, ah = 0; if (!open(f, L"BACK" + k, GUID_WICPixelFormat32bppBGRA, c, w, h) || !open(f, L"HERO" + k, GUID_WICPixelFormat8bppGray, a, aw, ah) || aw != w || ah != h) return false;
        o.bw = w; o.bh = h; o.under.clear(); o.under.emplace_back((size_t)w * h * 4); std::vector<BYTE>& p = o.under[0]; std::vector<BYTE> q((size_t)w * h);
        if (FAILED(c->CopyPixels(nullptr, w * 4, (UINT)p.size(), p.data())) || FAILED(a->CopyPixels(nullptr, w, (UINT)q.size(), q.data()))) return false;
        for (size_t i = 0; i < q.size(); i++) p[i * 4 + 3] = q[i];
        smaller(o.under, w, h); return true;
    }
    static void smaller(Levels& l, UINT w, UINT h) // smaller copies, so nothing shimmers when it is shown smaller
    {
        while (w > 64 && h > 64)
        {
            UINT nw = w / 2, nh = h / 2; std::vector<BYTE> n((size_t)nw * nh * 4); const std::vector<BYTE>& b = l.back();
            for (UINT y = 0; y < nh; y++) for (UINT x = 0; x < nw; x++) for (int q = 0; q < 4; q++) { size_t i = ((size_t)y * 2 * w + x * 2) * 4 + q; n[((size_t)y * nw + x) * 4 + q] = (BYTE)((b[i] + b[i + 4] + b[i + w * 4] + b[i + w * 4 + 4] + 2) / 4); }
            l.push_back(std::move(n)); w = nw; h = nh;
        }
    }
    static bool send(const Levels& l, UINT w, UINT h, ID3D11Device* dev, Com<ID3D11ShaderResourceView>& v)
    {
        D3D11_TEXTURE2D_DESC d = { w, h, (UINT)l.size(), 1, DXGI_FORMAT_B8G8R8A8_UNORM, { 1, 0 }, D3D11_USAGE_IMMUTABLE, D3D11_BIND_SHADER_RESOURCE, 0, 0 }; std::vector<D3D11_SUBRESOURCE_DATA> q; Com<ID3D11Texture2D> t;
        for (auto& x : l) { q.push_back({ x.data(), w * 4, 0 }); w /= 2; }
        return SUCCEEDED(dev->CreateTexture2D(&d, q.data(), &t)) && SUCCEEDED(dev->CreateShaderResourceView(t, nullptr, &v));
    }
    static bool send(One& o, ID3D11Device* dev)
    {
        if (!send(o.level, o.w, o.h, dev, o.view) || (!o.under.empty() && !send(o.under, o.bw, o.bh, dev, o.back))) return false;
        D3D11_TEXTURE2D_DESC d = { (UINT)o.mw, (UINT)o.mh, 1, 1, DXGI_FORMAT_R8_UNORM, { 1, 0 }, D3D11_USAGE_IMMUTABLE, D3D11_BIND_SHADER_RESOURCE, 0, 0 }; D3D11_SUBRESOURCE_DATA k = { o.near_.data(), (UINT)o.mw, 0 }; Com<ID3D11Texture2D> m;
        return SUCCEEDED(dev->CreateTexture2D(&d, &k, &m)) && SUCCEEDED(dev->CreateShaderResourceView(m, nullptr, &o.map));
    }
};
