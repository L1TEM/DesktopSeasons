#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_3.h>
#include <dcomp.h>
#include <wrl/client.h>
#include <memory>
#include <new>
#include "Sim.h"
#include "Vs.h"
#include "Ps.h"

using Microsoft::WRL::ComPtr;
#define CHECK(call) do { HRESULT hr_ = (call); if (FAILED(hr_)) return hr_; } while (0)
#define API extern "C" __declspec(dllexport)

namespace {
constexpr UINT capacity = 300;
struct Frame {
    float width, height, dt, speed;
    UINT kind, style, count, previousCount, seed, paletteSize, reserved0, reserved1;
};
static_assert(sizeof(Frame) == 48);

struct Renderer {
    ComPtr<ID3D11Device> device;
    ComPtr<ID3D11DeviceContext> context;
    ComPtr<IDXGISwapChain1> chain;
    ComPtr<IDCompositionDevice> compositor;
    ComPtr<IDCompositionTarget> target;
    ComPtr<IDCompositionVisual> visual;
    ComPtr<IDCompositionEffectGroup> effect;
    ComPtr<ID3D11RenderTargetView> output;
    ComPtr<ID3D11Buffer> constants;
    ComPtr<ID3D11UnorderedAccessView> stateWrite;
    ComPtr<ID3D11ShaderResourceView> stateRead;
    Frame frame{};
    float opacity = 1;

    HRESULT setup(HWND hwnd, UINT kind) {
        frame.kind = kind;
        frame.seed = GetTickCount();
        RECT rc{};
        if (!GetClientRect(hwnd, &rc) || rc.right <= 0 || rc.bottom <= 0) return E_INVALIDARG;

        const D3D_FEATURE_LEVEL level = D3D_FEATURE_LEVEL_11_0;
        CHECK(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr,
            D3D11_CREATE_DEVICE_BGRA_SUPPORT, &level, 1, D3D11_SDK_VERSION, &device, nullptr, &context));
        ComPtr<IDXGIDevice> dxgi;
        ComPtr<IDXGIAdapter> adapter;
        ComPtr<IDXGIFactory2> factory;
        CHECK(device.As(&dxgi));
        CHECK(dxgi->GetAdapter(&adapter));
        CHECK(adapter->GetParent(IID_PPV_ARGS(&factory)));

        DXGI_SWAP_CHAIN_DESC1 desc{};
        desc.Width = rc.right;
        desc.Height = rc.bottom;
        desc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
        desc.SampleDesc.Count = 1;
        desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        desc.BufferCount = 2;
        desc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
        desc.AlphaMode = DXGI_ALPHA_MODE_PREMULTIPLIED;
        desc.Scaling = DXGI_SCALING_STRETCH;
        CHECK(factory->CreateSwapChainForComposition(device.Get(), &desc, nullptr, &chain));
        ComPtr<ID3D11Texture2D> back;
        CHECK(chain->GetBuffer(0, IID_PPV_ARGS(&back)));
        CHECK(device->CreateRenderTargetView(back.Get(), nullptr, &output));

        ComPtr<ID3D11ComputeShader> cs;
        ComPtr<ID3D11VertexShader> vs;
        ComPtr<ID3D11PixelShader> ps;
        CHECK(device->CreateComputeShader(g_Simulate, sizeof(g_Simulate), nullptr, &cs));
        CHECK(device->CreateVertexShader(g_Sprite, sizeof(g_Sprite), nullptr, &vs));
        CHECK(device->CreatePixelShader(g_Shade, sizeof(g_Shade), nullptr, &ps));
        context->CSSetShader(cs.Get(), nullptr, 0);
        context->VSSetShader(vs.Get(), nullptr, 0);
        context->PSSetShader(ps.Get(), nullptr, 0);
        D3D11_BUFFER_DESC buffer{};
        buffer.Usage = D3D11_USAGE_DYNAMIC;
        buffer.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
        buffer.ByteWidth = sizeof(Frame);
        buffer.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
        CHECK(device->CreateBuffer(&buffer, nullptr, &constants));
        context->VSSetConstantBuffers(0, 1, constants.GetAddressOf());
        context->CSSetConstantBuffers(0, 1, constants.GetAddressOf());
        buffer.Usage = D3D11_USAGE_DEFAULT;
        buffer.CPUAccessFlags = 0;
        buffer.StructureByteStride = 68; // sizeof(Particle) in Weather.hlsl
        buffer.ByteWidth = capacity * buffer.StructureByteStride;
        buffer.BindFlags = D3D11_BIND_UNORDERED_ACCESS | D3D11_BIND_SHADER_RESOURCE;
        buffer.MiscFlags = D3D11_RESOURCE_MISC_BUFFER_STRUCTURED;
        ComPtr<ID3D11Buffer> particles;
        CHECK(device->CreateBuffer(&buffer, nullptr, &particles));
        CHECK(device->CreateUnorderedAccessView(particles.Get(), nullptr, &stateWrite));
        CHECK(device->CreateShaderResourceView(particles.Get(), nullptr, &stateRead));

        D3D11_SAMPLER_DESC sampler{};
        sampler.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR;
        sampler.AddressU = sampler.AddressV = sampler.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
        sampler.MipLODBias = -.7f;
        sampler.MaxLOD = D3D11_FLOAT32_MAX;
        sampler.ComparisonFunc = D3D11_COMPARISON_NEVER;
        ComPtr<ID3D11SamplerState> filter;
        CHECK(device->CreateSamplerState(&sampler, &filter));
        context->PSSetSamplers(0, 1, filter.GetAddressOf());
        D3D11_BLEND_DESC blend{};
        auto& rt = blend.RenderTarget[0];
        rt.BlendEnable = TRUE;
        rt.SrcBlend = rt.SrcBlendAlpha = D3D11_BLEND_ONE;
        rt.DestBlend = rt.DestBlendAlpha = D3D11_BLEND_INV_SRC_ALPHA;
        rt.BlendOp = rt.BlendOpAlpha = D3D11_BLEND_OP_ADD;
        rt.RenderTargetWriteMask = D3D11_COLOR_WRITE_ENABLE_ALL;
        ComPtr<ID3D11BlendState> premultiplied;
        CHECK(device->CreateBlendState(&blend, &premultiplied));
        context->OMSetBlendState(premultiplied.Get(), nullptr, ~0u);
        D3D11_VIEWPORT viewport{0, 0, float(desc.Width), float(desc.Height), 0, 1};
        context->RSSetViewports(1, &viewport);
        context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);

        CHECK(DCompositionCreateDevice(dxgi.Get(), IID_PPV_ARGS(&compositor)));
        CHECK(compositor->CreateTargetForHwnd(hwnd, TRUE, &target));
        CHECK(compositor->CreateVisual(&visual));
        CHECK(compositor->CreateEffectGroup(&effect));
        CHECK(visual->SetEffect(effect.Get()));
        CHECK(visual->SetContent(chain.Get()));
        CHECK(target->SetRoot(visual.Get()));
        return compositor->Commit();
    }

    ~Renderer() {
        if (target) {
            target->SetRoot(nullptr);
            compositor->Commit();
        }
        if (context) context->ClearState();
    }
};
}

API HRESULT CreateWeather(HWND hwnd, UINT kind, Renderer** result) {
    if (!result || kind > 4) return E_INVALIDARG;
    *result = nullptr;
    std::unique_ptr<Renderer> r(new(std::nothrow) Renderer);
    if (!r) return E_OUTOFMEMORY;
    CHECK(r->setup(hwnd, kind));
    *result = r.release();
    return S_OK;
}

API void ReleaseWeather(Renderer* r) { delete r; }

API HRESULT SetSprites(Renderer* r, UINT style, UINT w, UINT h, UINT slices, const BYTE* data, UINT bytes) {
    if (!r || style > 2 || !data || !w || !h || !slices || w > 2048 || h > 2048 ||
        slices > 8 || bytes != w * h * slices * 4) return E_INVALIDARG;
    D3D11_TEXTURE2D_DESC desc{};
    desc.Width = w;
    desc.Height = h;
    desc.ArraySize = slices;
    desc.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
    desc.SampleDesc.Count = 1;
    desc.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
    desc.MiscFlags = D3D11_RESOURCE_MISC_GENERATE_MIPS;
    ComPtr<ID3D11Texture2D> texture;
    CHECK(r->device->CreateTexture2D(&desc, nullptr, &texture));
    texture->GetDesc(&desc);
    for (UINT i = 0; i < slices; ++i)
        r->context->UpdateSubresource(texture.Get(), D3D11CalcSubresource(0, i, desc.MipLevels),
            nullptr, data + i * w * h * 4, w * 4, 0);
    // Force the array view even when there is only one sprite.
    D3D11_SHADER_RESOURCE_VIEW_DESC view{};
    view.Format = desc.Format;
    view.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2DARRAY;
    view.Texture2DArray.ArraySize = slices;
    view.Texture2DArray.MipLevels = desc.MipLevels;
    ComPtr<ID3D11ShaderResourceView> images;
    CHECK(r->device->CreateShaderResourceView(texture.Get(), &view, &images));
    r->context->GenerateMips(images.Get());
    r->context->PSSetShaderResources(1, 1, images.GetAddressOf());
    r->frame.style = style;
    r->frame.paletteSize = slices;
    return S_OK;
}

API HRESULT WeatherOpacity(Renderer* r, float opacity) {
    if (r->opacity == opacity) return S_OK;
    CHECK(r->effect->SetOpacity(opacity));
    CHECK(r->compositor->Commit());
    r->opacity = opacity;
    return S_OK;
}

API HRESULT DrawWeather(Renderer* r, UINT count, float width, float height, float dt, float speed) {
    if (!r || count > capacity || !r->frame.paletteSize || width <= 0 || height <= 0) return E_INVALIDARG;
    auto& frame = r->frame;
    auto* ctx = r->context.Get();
    frame.width = width;
    frame.height = height;
    frame.dt = dt;
    frame.speed = speed;
    frame.count = count;
    frame.seed += 1664525u;
    D3D11_MAPPED_SUBRESOURCE mapped{};
    CHECK(ctx->Map(r->constants.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped));
    memcpy(mapped.pData, &frame, sizeof(frame));
    ctx->Unmap(r->constants.Get(), 0);
    constexpr float clear[4]{};
    ctx->ClearRenderTargetView(r->output.Get(), clear);
    if (count) {
        ctx->CSSetUnorderedAccessViews(0, 1, r->stateWrite.GetAddressOf(), nullptr);
        ctx->Dispatch((count + 63) / 64, 1, 1);
        ID3D11UnorderedAccessView* none = nullptr;
        ctx->CSSetUnorderedAccessViews(0, 1, &none, nullptr);
        ctx->VSSetShaderResources(0, 1, r->stateRead.GetAddressOf());
        ctx->OMSetRenderTargets(1, r->output.GetAddressOf(), nullptr);
        ctx->DrawInstanced(4, count, 0, 0);
        ID3D11ShaderResourceView* empty = nullptr;
        ctx->VSSetShaderResources(0, 1, &empty);
    }
    frame.previousCount = count;
    return r->chain->Present(0, 0);
}
