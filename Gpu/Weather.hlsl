// Positions and sprite sizes are in WPF DIPs. One thread owns one particle.
// Kinds match WeatherKind. The original C# simulation remains the WPF fallback.
#define SNOW 0
#define RAIN 1
#define LEAVES 2
#define SAKURA 3
#define COMET 4
cbuffer Frame : register(b0)
{
    float2 screen;
    float dt, speed; // dt in 30 Hz units
    uint kind, style, count, previousCount;
    uint seed, paletteSize, reserved0, reserved1;
};

struct Particle
{
    float2 pos, velocity;
    float phase, spin, size, alpha;
    float opacity, angle, fold, splash;
    uint palette, rng;
    float2 dimensions;
    uint appliedStyle;
};

#ifdef SIMULATE
RWStructuredBuffer<Particle> states : register(u0);

float random01(inout uint state)
{
    state ^= state << 13;
    state ^= state >> 17;
    state ^= state << 5;
    return (state >> 8) * (1.0 / 16777216.0);
}

void flight(inout Particle p, bool initial)
{
    float heading = radians(24 + 24 * random01(p.rng));
    float v = 10 + p.size * 7 + 6 * random01(p.rng);
    p.velocity = float2(-cos(heading), sin(heading)) * v;
    p.angle = -heading;
    float2 bounds = .95 * screen / abs(p.velocity);
    p.spin = max(1, min(30 + random01(p.rng) * 29, min(bounds.x, bounds.y)));
    float start = random01(p.rng);
    p.phase = initial ? start * p.spin * .72 : -5 - start * 33;
    float2 travel = abs(p.velocity) * p.spin;
    p.pos.x = .74 * travel.x + random01(p.rng) * (screen.x - .64 * travel.x);
    p.pos.y = -.1 * travel.y + random01(p.rng) * (screen.y - .74 * travel.y);
    if (initial) p.pos += p.velocity * p.phase;
}

void initialize(inout Particle p, uint id)
{
    p = (Particle)0;
    p.rng = (seed + 2654435769u * (id + 1)) | 1u;
    p.pos.x = random01(p.rng) * screen.x;
    p.pos.y = random01(p.rng) * screen.y;
    p.phase = random01(p.rng) * 6.2831853;
    if (kind == COMET)
    {
        p.palette = (uint)(random01(p.rng) * 4);
        p.size = .68 + random01(p.rng) * .58;
        p.alpha = .67 + random01(p.rng) * .33;
        flight(p, true);
    }
    else if (kind == RAIN) p.alpha = .35 + random01(p.rng) * .45;
    else if (kind == SNOW)
    {
        p.velocity.x = random01(p.rng) * .45 - .225;
        p.velocity.y = random01(p.rng);
    }
    else
    {
        bool leaves = kind == LEAVES;
        p.palette = (uint)(random01(p.rng) * paletteSize);
        p.velocity.x = .3 + random01(p.rng) * (leaves ? 1.1 : 1.3);
        p.velocity.y = (leaves ? .7 : .5) + random01(p.rng) * (leaves ? 1.4 : 1.1);
        p.spin = (random01(p.rng) - .5) * (leaves ? 5 : 6);
        p.size = .65 + random01(p.rng) * .8;
    }
}

void configure(inout Particle p)
{
    p.fold = 1;
    p.splash = 0;
    if (kind == COMET) return;
    p.angle = 0;
    bool detail = style == 2;
    float a = random01(p.rng);
    float b = random01(p.rng);
    if (!style)
    {
        p.dimensions = 1 + a * 3;
        p.opacity = .25 + b * .55;
        if (kind == RAIN)
        {
            p.size = p.dimensions.x;
            p.velocity.x = random01(p.rng) * .45 - .225;
            p.velocity.y = .25 + random01(p.rng) * 1.1;
        }
    }
    else if (kind == SNOW)
    {
        p.dimensions = detail ? 17 + a * 13 : 9 + a * 7;
        p.opacity = detail ? .65 + b * .3 : .45 + b * .45;
    }
    else if (kind == RAIN)
    {
        p.size = floor(detail ? 22 + a * 20 : 13 + a * 14);
        p.velocity.y = detail ? 8 + b * 10 : 6 + b * 7;
        p.velocity.x = .55 + random01(p.rng) * 1.25;
        p.dimensions = float2((detail ? 4.8 : 3) + p.alpha, p.size);
        p.opacity = detail ? min(1, p.alpha + .22) : p.alpha;
    }
    else
    {
        float w = kind == LEAVES ? p.size * (detail ? 23 : 17) : (detail ? 14 + a * 9 : 8 + a * 6);
        p.dimensions = float2(w, w * (kind == LEAVES ? 1.17 : .92));
        p.opacity = detail ? .75 + b * .23 : .62 + b * .33;
    }
}

void rain(inout Particle p, float delta)
{
    bool respawn = false;
    if (p.splash > 0)
    {
        p.splash = max(0, p.splash - delta);
        if (p.splash > 0) { p.opacity = p.alpha * p.splash / 5.5; return; }
        p.opacity = min(1, p.alpha + .22);
        respawn = true;
    }
    else
    {
        p.pos.y += p.velocity.y * delta;
        p.phase += (style ? .021 : .025) * delta;
        if (p.phase >= 6.2831853) p.phase -= 6.2831853;
        if (!style) p.pos.x += p.velocity.x * delta + sin(p.phase) * .03 * dt;
        else
        {
            float drift = p.velocity.x + sin(p.phase) * (style == 2 ? .55 : .32);
            p.pos.x += drift * delta;
            p.angle = -atan2(drift, p.velocity.y);
            if (style == 2 && p.alpha > .64 && p.pos.y + p.size >= screen.y - 3)
            {
                p.pos.x -= sin(p.angle) * p.size + 8;
                p.pos.y = screen.y - 10;
                p.splash = 5.5;
                p.opacity = p.alpha;
            }
        }
        respawn = p.pos.y > screen.y + p.size;
    }
    if (respawn)
    {
        p.pos.y = -p.size - random01(p.rng) * 100;
        p.pos.x = random01(p.rng) * screen.x;
    }
    if (p.pos.x > screen.x + 20) p.pos.x = -10;
    if (p.pos.x < -20) p.pos.x = screen.x + 10;
}

void fall(inout Particle p, float delta)
{
    bool snow = kind == SNOW, leaves = kind == LEAVES, detail = style == 2;
    float2 v = p.velocity;
    p.phase += .025 * delta;
    // Keep fine motion at long uptimes. Snow phases repeat at 200*pi for sway and drift.
    if (p.phase >= 628.3185307)
    {
        p.phase -= 628.3185307;
        if (snow) p.spin = fmod(p.spin + 628.3185307 * (detail ? 39 : 22), 360);
    }
    if (snow) v.y = .25 + v.y * (detail ? .75 : 1.1);
    if (style && snow)
    {
        float sway = sin(p.phase * 1.45);
        v.y *= 1 + cos(p.phase * .67) * .2;
        v.x += sway * (detail ? .93 : .57);
        p.angle = radians(p.spin + p.phase * (detail ? 39 : 22) + sway * 13);
    }
    else if (style)
    {
        float flutter, roll;
        sincos(p.phase * 2.1, flutter, roll);
        v.x += flutter * (detail ? (leaves ? 1.35 : 1.05) : .75);
        v.y *= 1 + roll * (leaves ? .25 : .18);
        p.angle += radians((p.spin * .42 + roll * .65) * delta);
        if (abs(p.angle) > 6.2831853) p.angle -= sign(p.angle) * 6.2831853;
        p.fold = 1 - (detail ? .53 : .22) * (1 - abs(roll));
    }
    p.pos += v * delta;
    float edge = snow ? 0 : (leaves ? 30 : 25);
    if (p.pos.y > screen.y + edge)
    {
        p.pos.y = kind == SAKURA ? -20 : -30;
        p.pos.x = random01(p.rng) * screen.x;
    }
    if (p.pos.x < -edge) p.pos.x = screen.x + edge - (snow ? 0 : 10);
    if (p.pos.x > screen.x + edge) p.pos.x = (snow ? 0 : 10) - edge;
}

[numthreads(64,1,1)]
void Simulate(uint id : SV_DispatchThreadID)
{
    if (id >= count) return;
    Particle p = states[id];
    if (id >= previousCount) initialize(p, id);
    if (id >= previousCount || p.appliedStyle != style)
    {
        configure(p);
        p.appliedStyle = style;
    }
    float delta = dt * speed;
    if (kind == COMET)
    {
        p.phase += delta;
        if (p.phase >= p.spin) flight(p, false);
        if (p.phase > 0) p.pos += p.velocity * min(p.phase, delta);
        float t = p.phase / p.spin;
        p.opacity = p.alpha * smoothstep(0, 1, min(t / .16, (1 - t) / .34));
    }
    else if (kind == RAIN) rain(p, delta);
    else fall(p, delta);
    states[id] = p;
}
#else
StructuredBuffer<Particle> particles : register(t0);
Texture2DArray sprites : register(t1);
SamplerState filtering : register(s0);

struct Vertex
{
    float4 position : SV_Position;
    float3 uv : TEXCOORD;
    float opacity : COLOR;
};

Vertex Sprite(uint corner : SV_VertexID, uint id : SV_InstanceID)
{
    Particle p = particles[id];
    float2 uv = float2(corner & 1, corner >> 1);
    float2 anchor = p.pos, local;
    if (kind == COMET)
        local = (uv * float2(216,32) - float2(18,16)) * float2(style == 0 ? .52 : (style == 1 ? .82 : 1), 1) * p.size;
    else if (p.splash > 0)
    {
        p.angle = 0;
        p.palette = 1;
        local = uv * float2(20,8);
    }
    else if (kind == RAIN || style == 0) local = uv * p.dimensions;
    else
    {
        anchor += .5 * p.dimensions;
        local = (uv - .5) * p.dimensions;
        local.x *= p.fold;
    }
    float s,c;
    sincos(p.angle, s, c);
    float2 pos = anchor + float2(c * local.x - s * local.y, s * local.x + c * local.y);
    Vertex output;
    output.position = float4(pos / screen * float2(2,-2) + float2(-1,1), 0, 1);
    output.uv = float3(uv, p.palette);
    output.opacity = p.opacity;
    return output;
}

float4 Shade(Vertex input) : SV_Target
{
    return sprites.Sample(filtering, input.uv) * input.opacity;
}
#endif
