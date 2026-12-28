// Drawing with Direct3D 11. Everything is made before the window shows, so a frame never waits for anything new.
#pragma once
#include <windows.h>
#include <d3d11_1.h>
#include <dxgi1_3.h>
#include <d2d1_1.h>
#include <dwrite_1.h>
#include <dcomp.h>
#include <string>
#include <map>
#include <memory>
#include "mesh.h"
#include "logo.h"
#include "shaders.inc"

template <class T> struct Com
{
    T* p = nullptr;
    Com() {} Com(const Com& o) : p(o.p) { if (p) p->AddRef(); } ~Com() { drop(); }
    Com& operator=(const Com& o) { if (o.p) o.p->AddRef(); drop(); p = o.p; return *this; }
    void drop() { if (p) { T* q = p; p = nullptr; q->Release(); } }
    T* operator->() const { return p; } operator T*() const { return p; } T** operator&() { drop(); return &p; }
    void** any() { drop(); return (void**)&p; }
};
struct Fail { const char* what; HRESULT hr; };
inline void need(HRESULT h, const char* what) { if (FAILED(h)) throw Fail{ what, h }; }

struct Target { Com<ID3D11Texture2D> t; Com<ID3D11RenderTargetView> r; Com<ID3D11ShaderResourceView> s; int w = 0, h = 0; };
struct Surface2D // a window's own picture
{
    HWND wnd = nullptr; int w = 0, h = 0;
    Com<IDXGISwapChain2> chain; Com<IDCompositionTarget> target; Com<IDCompositionVisual> visual;
    Com<ID3D11RenderTargetView> back; Com<ID2D1Bitmap1> page; HANDLE ready = nullptr;
    ~Surface2D() { if (ready) CloseHandle(ready); }
};
// Where the silk is, how bright it, its light, the dust and the strands are: the places of SatinSky in the launcher's Satin.cs. The first is
// its welcome screen. The others, the steps of its first setup, are only shown if there are no pictures.
struct Silk { float shift, level, power, corner, tilt, dust, floor, arc, x, y; };
const Silk SILKS[] = { { 0, 0.715f, 0.8f, 0, 0, 1, 0.70f, 0, 0, 0 }, { 0.55f, 0.17f, 0, 0.22f, -0.10f, 0, 0.95f, 1, 0, 0 }, { 1.15f, 0.86f, 0, 0.22f, 0.10f, 0, 0.95f, 1, 1, 0 }, { 1.80f, 0.19f, 0, 0.22f, 0.06f, 0, 0.95f, 1, 0, 1 }, { 2.45f, 0.18f, 0, 0.22f, -0.06f, 0, 0.95f, 1, 0.5f, -0.12f } };
const int MOODS = sizeof SILKS / sizeof *SILKS;
// The colours of the silk, as in the launcher's Theme.Colours (Ui.cs)
struct Colour { const char* name; V4 glow, shine; };
inline V4 rgb(int r, int g, int b) { return { r / 255.f, g / 255.f, b / 255.f, 0 }; }
const Colour COLOURS[] = { { "White", rgb(101, 111, 126), rgb(221, 226, 234) }, { "Red", rgb(150, 26, 34), rgb(255, 58, 64) }, { "Pink", rgb(172, 52, 94), rgb(255, 108, 166) }, { "Gold", rgb(138, 100, 30), rgb(255, 206, 92) }, { "Green", rgb(47, 122, 28), rgb(126, 224, 74) }, { "Midnight", rgb(36, 74, 146), rgb(92, 158, 255) }, { "Ember", rgb(150, 72, 32), rgb(255, 146, 80) }, { "Aurora", rgb(22, 112, 88), rgb(66, 226, 172) }, { "Violet", rgb(88, 54, 152), rgb(184, 128, 255) }, { "Graphite", rgb(62, 68, 78), rgb(132, 140, 152) } };
const int COLOUR_COUNT = sizeof COLOURS / sizeof *COLOURS;
const int POSTER_COUNT = 10;
struct Shown { ID3D11ShaderResourceView *view = nullptr, *map = nullptr, *back = nullptr; int w = 0, h = 0, mood = 0, poster = 0; float age = 0; }; // a game's picture, how near its parts are and which shader moves it; or the silk in one of its places
struct Look // what the last pass needs to know
{
    Shown a, b; bool two = false; float cross = 0, lit = 1, turn = 0, darkL = 0, darkB = 0, darkAll = 0, pulse = 0, pulseK = 0, pulseX = 0, pulseY = 0, fade = 1, radius = 14;
    float glass[4] = { 0,0,0,0 }, glassK = 0, rect[4] = { 0,0,0,0 }; bool flip = false; V4 glow = COLOURS[0].glow, shine = COLOURS[0].shine;
}; // lit: how bright the silk is; turn: 1 when it is mirrored; flip: whether the pictures are

struct FrameCB { V4 t, picture; };
struct SilkCB { V4 a, b, c, d, glow, shine; };
struct PostCB { V4 size, rect, mix, dark, glass, glassK, pulse, blur; };

struct Gfx
{
    Com<ID3D11Device> dev; Com<ID3D11DeviceContext> ctx; Com<IDXGIDevice1> dxgi; Com<IDCompositionDevice> comp;
    Com<ID2D1Factory1> d2f; Com<ID2D1Device> d2dev; Com<ID2D1DeviceContext> d2; Com<IDWriteFactory> dw;
    Com<ID3D11VertexShader> vsFull, vsFlip;
    Com<ID3D11PixelShader> psSatin, psMix, psDown, psBlur, psFinal, psFinalSilk, psFade, psPoster[POSTER_COUNT];
    Com<ID3D11SamplerState> lin; Com<ID3D11BlendState> opaque, fade; Com<ID3D11DepthStencilState> flat; Com<ID3D11RasterizerState> solid;
    Com<ID3D11Buffer> cbF, cbS, cbP;
    Target sceneA, sceneB, mixed, b1, b2a, b2b, b3a, b3b;
    int W = 0, H = 0; float part = 1; // part of the picture used: less on a slow graphics card
    bool turned = false; // this pass is mirrored
    UINT seed = 0; bool software = false;

    void shader(const BYTE* d, size_t n, Com<ID3D11VertexShader>& s) { need(dev->CreateVertexShader(d, n, nullptr, &s), "shader"); }
    void shader(const BYTE* d, size_t n, Com<ID3D11PixelShader>& s) { need(dev->CreatePixelShader(d, n, nullptr, &s), "shader"); }
    void buffer(Com<ID3D11Buffer>& b, UINT size)
    {
        D3D11_BUFFER_DESC d = { size, D3D11_USAGE_DYNAMIC, D3D11_BIND_CONSTANT_BUFFER, D3D11_CPU_ACCESS_WRITE, 0, 0 };
        need(dev->CreateBuffer(&d, nullptr, &b), "constants");
    }
    template <class T> void put(ID3D11Buffer* b, const T& v)
    {
        D3D11_MAPPED_SUBRESOURCE m;
        if (SUCCEEDED(ctx->Map(b, 0, D3D11_MAP_WRITE_DISCARD, 0, &m))) { memcpy(m.pData, &v, sizeof v); ctx->Unmap(b, 0); }
    }
    void make(Target& t, int w, int h, DXGI_FORMAT f0)
    {
        t.w = w; t.h = h; D3D11_TEXTURE2D_DESC d = { (UINT)w, (UINT)h, 1, 1, f0, { 1, 0 }, D3D11_USAGE_DEFAULT, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE, 0, 0 };
        need(dev->CreateTexture2D(&d, nullptr, &t.t), "picture"); need(dev->CreateRenderTargetView(t.t, nullptr, &t.r), "picture"); need(dev->CreateShaderResourceView(t.t, nullptr, &t.s), "picture");
    }
    Gfx(int w, int h, bool card = true) : W(w), H(h) // card: false draws without the graphics card, for tests
    {
        D3D_FEATURE_LEVEL want[] = { D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0 };
        UINT flags = D3D11_CREATE_DEVICE_BGRA_SUPPORT;
        if (!card || FAILED(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, flags, want, 2, D3D11_SDK_VERSION, &dev, nullptr, &ctx)))
        {
            software = true; part = 0.5f;
            need(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_WARP, nullptr, flags, want, 2, D3D11_SDK_VERSION, &dev, nullptr, &ctx), "Direct3D 11");
        }
        need(dev->QueryInterface(__uuidof(IDXGIDevice1), dxgi.any()), "DXGI");
        need(DCompositionCreateDevice(dxgi, __uuidof(IDCompositionDevice), comp.any()), "DirectComposition");
        need(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, __uuidof(ID2D1Factory1), nullptr, d2f.any()), "Direct2D");
        need(d2f->CreateDevice(dxgi, &d2dev), "Direct2D"); need(d2dev->CreateDeviceContext(D2D1_DEVICE_CONTEXT_OPTIONS_NONE, &d2), "Direct2D");
        need(DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)&dw), "DirectWrite");
        d2->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);

#define SH(n) shader(n##_cso, sizeof n##_cso, n);
        SH(vsFull) SH(vsFlip) SH(psSatin) SH(psMix) SH(psDown) SH(psBlur) SH(psFinal) SH(psFinalSilk) SH(psFade)
#undef SH
#define SH(n) shader(psP##n##_cso, sizeof psP##n##_cso, psPoster[n - 1]);
        SH(1) SH(2) SH(3) SH(4) SH(5) SH(6) SH(7) SH(8) SH(9) SH(10)
#undef SH
        buffer(cbF, sizeof(FrameCB)); buffer(cbS, sizeof(SilkCB)); buffer(cbP, sizeof(PostCB));

        D3D11_SAMPLER_DESC sd = {}; sd.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR; sd.AddressU = sd.AddressV = sd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; sd.MaxLOD = D3D11_FLOAT32_MAX; sd.ComparisonFunc = D3D11_COMPARISON_NEVER;
        need(dev->CreateSamplerState(&sd, &lin), "sampler");
        auto blend = [&](Com<ID3D11BlendState>& b, bool on, D3D11_BLEND s, D3D11_BLEND d) { D3D11_BLEND_DESC q = {}; q.RenderTarget[0] = { on, s, d, D3D11_BLEND_OP_ADD, s, d, D3D11_BLEND_OP_ADD, 15 }; need(dev->CreateBlendState(&q, &b), "blend"); };
        blend(opaque, false, D3D11_BLEND_ONE, D3D11_BLEND_ZERO); blend(fade, true, D3D11_BLEND_ZERO, D3D11_BLEND_SRC_ALPHA);
        { D3D11_DEPTH_STENCIL_DESC q = {}; q.DepthFunc = D3D11_COMPARISON_ALWAYS; need(dev->CreateDepthStencilState(&q, &flat), "depth state"); D3D11_RASTERIZER_DESC r = {}; r.FillMode = D3D11_FILL_SOLID; r.CullMode = D3D11_CULL_NONE; r.DepthClipEnable = TRUE; need(dev->CreateRasterizerState(&r, &solid), "raster"); }

        const DXGI_FORMAT hdr = DXGI_FORMAT_R11G11B10_FLOAT;
        make(sceneA, W, H, hdr); make(sceneB, W, H, hdr); make(mixed, W, H, hdr);
        make(b1, W / 2, H / 2, hdr); make(b2a, W / 4, H / 4, hdr); make(b2b, W / 4, H / 4, hdr); make(b3a, W / 16, H / 16, hdr); make(b3b, W / 16, H / 16, hdr);
    }

    // Gives a window a picture of its own, with transparency
    void attach(Surface2D& s, HWND wnd, int w, int h)
    {
        s.wnd = wnd; s.w = w; s.h = h;
        Com<IDXGIAdapter> a; need(dxgi->GetAdapter(&a), "adapter"); Com<IDXGIFactory2> f2; need(a->GetParent(__uuidof(IDXGIFactory2), f2.any()), "DXGI 1.2");
        DXGI_SWAP_CHAIN_DESC1 d = {}; d.Width = w; d.Height = h; d.Format = DXGI_FORMAT_B8G8R8A8_UNORM; d.SampleDesc.Count = 1; d.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT; d.BufferCount = 3;
        d.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL; d.AlphaMode = DXGI_ALPHA_MODE_PREMULTIPLIED; d.Flags = DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT;
        Com<IDXGISwapChain1> c; need(f2->CreateSwapChainForComposition(dev, &d, nullptr, &c), "swap chain");
        need(c->QueryInterface(__uuidof(IDXGISwapChain2), s.chain.any()), "swap chain"); s.chain->SetMaximumFrameLatency(2); s.ready = s.chain->GetFrameLatencyWaitableObject();
        need(comp->CreateTargetForHwnd(wnd, TRUE, &s.target), "composition"); need(comp->CreateVisual(&s.visual), "composition");
        s.visual->SetContent(s.chain); s.target->SetRoot(s.visual); need(comp->Commit(), "composition");
        Com<ID3D11Texture2D> b; need(s.chain->GetBuffer(0, __uuidof(ID3D11Texture2D), b.any()), "back buffer"); need(dev->CreateRenderTargetView(b, nullptr, &s.back), "back buffer");
        Com<IDXGISurface> ds; need(b->QueryInterface(__uuidof(IDXGISurface), ds.any()), "surface");
        D2D1_BITMAP_PROPERTIES1 bp = {}; bp.pixelFormat = { DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED }; bp.dpiX = bp.dpiY = 96; bp.bitmapOptions = D2D1_BITMAP_OPTIONS_TARGET | D2D1_BITMAP_OPTIONS_CANNOT_DRAW;
        need(d2->CreateBitmapFromDxgiSurface(ds, &bp, &s.page), "page");
    }

    // ------------------------------------------------------------ passes
    void view(float w, float h) { D3D11_VIEWPORT v = { 0, 0, w, h, 0, 1 }; ctx->RSSetViewports(1, &v); }
    void unbind() { ID3D11ShaderResourceView* z[4] = {}; ctx->PSSetShaderResources(0, 4, z); }
    void full(ID3D11PixelShader* p, ID3D11RenderTargetView* to, float w, float h, ID3D11ShaderResourceView* a, ID3D11ShaderResourceView* b = nullptr, ID3D11ShaderResourceView* c = nullptr, ID3D11ShaderResourceView* d = nullptr, ID3D11BlendState* bs = nullptr)
    {
        unbind(); ctx->OMSetRenderTargets(1, &to, nullptr); view(w, h);
        ID3D11ShaderResourceView* t[4] = { a, b, c, d }; ctx->PSSetShaderResources(0, 4, t);
        ctx->OMSetBlendState(bs ? bs : opaque.p, nullptr, ~0u); ctx->OMSetDepthStencilState(flat, 0);
        ctx->VSSetShader(turned ? vsFlip : vsFull, nullptr, 0); ctx->PSSetShader(p, nullptr, 0); ctx->Draw(3, 0);
    }
    void common()
    {
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST); ctx->IASetInputLayout(nullptr); ctx->RSSetState(solid);
        ID3D11Buffer* c[] = { cbF, cbS, cbP }; ctx->VSSetConstantBuffers(0, 3, c); ctx->PSSetConstantBuffers(0, 3, c);
        ID3D11SamplerState* s[] = { lin }; ctx->PSSetSamplers(0, 1, s);
    }
    void silk(int mood, float t, const Look& k)
    {
        const Silk& q = SILKS[mood % MOODS]; put(cbS, SilkCB{ { t, q.shift, q.level, q.power * k.lit }, { q.corner * k.lit, 0, q.tilt, q.dust * k.lit }, { q.floor, q.arc * k.lit, q.x, q.y }, { k.turn, 0, 0, 0 }, k.glow, k.shine });
    }
    void scene(const Shown& n, float t, const Look& k, Target& to)
    {
        float w = floorf(W * part), h = floorf(H * part);
        if (!n.view) { silk(n.mood, t, k); full(psSatin, to.r, w, h, nullptr); return; }
        put(cbF, FrameCB{ { t, (float)W / H, n.age, 0 }, { (float)n.w, (float)n.h, std::max(0.f, log2f(n.h / h)), 0 } }); turned = k.flip; full(psPoster[n.poster], to.r, w, h, n.view, n.map, n.back); turned = false;
    }

    void render(Surface2D& s, const Look& k, float t)
    {
        common(); PostCB c = {}; bool two = k.two && k.cross > 0; auto isSilk = [](const Shown& n) { return n.view ? 0.f : 1.f; };
        float only = two ? mix(isSilk(k.a), isSilk(k.b), smooth(0, 1, k.cross)) : isSilk(k.a); bool shade = only < 1 || k.glassK > 0 || k.darkL > 0 || k.darkB > 0, sharp = !shade && part >= 1; // nothing but silk is drawn straight into the window
        if (sharp) silk(k.a.mood, t, k);
        else
        {
            scene(k.a, t, k, sceneA); if (two) scene(k.b, t, k, sceneB);
            c.mix = { two ? k.cross : 0, part, 0, 1 }; put(cbP, c);
            full(psMix, mixed.r, (float)W, (float)H, sceneA.s, two ? sceneB.s : sceneA.s);
            auto down = [&](Target& from, Target& to) { c.blur = { 0, 0, 0.5f / to.w, 0.5f / to.h }; put(cbP, c); full(psDown, to.r, (float)to.w, (float)to.h, from.s); };
            auto soft = [&](Target& a, Target& b, int n) { for (int i = 0; i < n; i++) { c.blur = { 1.f / a.w, 0, 0, 0 }; put(cbP, c); full(psBlur, b.r, (float)a.w, (float)a.h, a.s); c.blur = { 0, 1.f / a.h, 0, 0 }; put(cbP, c); full(psBlur, a.r, (float)a.w, (float)a.h, b.s); } };
            if (shade) { down(mixed, b1); down(b1, b2a); soft(b2a, b2b, 1); down(b2a, b3a); soft(b3a, b3b, 2); }
        }
        c.size = { (float)s.w, (float)s.h, k.radius, k.fade }; c.rect = { k.rect[0], k.rect[1], k.rect[2], k.rect[3] }; c.mix = { 0, part, only, 1 };
        c.dark = { k.darkL, k.darkB, k.darkAll, (float)(seed++ % 61) }; c.glass = { k.glass[0], k.glass[1], k.glass[2], k.glass[3] }; c.glassK = { k.glassK, 16.f * s.h / 720, k.pulse, k.pulseK }; c.pulse = { k.pulseX, k.pulseY, 0, k.flip ? 1.f : 0.f };
        put(cbP, c);
        if (sharp) full(psFinalSilk, s.back, (float)s.w, (float)s.h, nullptr); else full(psFinal, s.back, (float)s.w, (float)s.h, mixed.s, shade ? b2a.s.p : nullptr, shade ? b3a.s.p : nullptr);
        unbind(); ctx->OMSetRenderTargets(0, nullptr, nullptr);
    }
    // Lowers the opacity of all that is drawn; the last step before showing it
    void dim(Surface2D& s) { common(); full(psFade, s.back, (float)s.w, (float)s.h, nullptr, nullptr, nullptr, nullptr, fade); ctx->OMSetRenderTargets(0, nullptr, nullptr); }
};
