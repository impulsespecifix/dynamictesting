using System.Diagnostics;
using System.Numerics;
using Meitou.Data.World;
using Meitou.Game.Rendering.Particles;

namespace Meitou.Game.Effects;

/// <summary>
/// Meitou's raindrop splashes (docs/formats/weather.md "Rain splashes"; testing only, engine choice): while it rains, drops landing in front of
/// the camera throw up a small grey splash, the game's own foot-splash system (<see cref="System"/>) at a quarter of its size, on the terrain or,
/// where the water is higher, a little larger on the water, or on a building's floors and roofs and on rocks where they are higher. As many as the
/// rain is heavy; none inside a building's hull, and the scene's depth hides those under what the floor queries miss. They land in a fan from
/// the ground under the eye out to a long range (<see cref="Fan"/>), thicker near the camera, and each grows with its own distance from the eye,
/// a little less than the distance, so on screen they shrink slowly far off. Additive, a cool grey. Display only.
/// </summary>
sealed class RainSplashes(GameHost host)
{
    /// <summary>
    /// The particle system a splash on the ground plays: the game's <c>Footsplashes01</c> (three billboards of the <c>Footsplash</c> crown
    /// textures, 0.2 to 0.5 s).
    /// </summary>
    const string System = "Footsplashes01";

    /// <summary>
    /// The particle system a splash on the water plays: Meitou's <see cref="WaterScript"/>.
    /// </summary>
    const string WaterSystem = "meitou_rain_water_splash";

    /// <summary>
    /// The particle system a drop of acid rain plays, on the ground and the water alike: Meitou's <see cref="AcidScript"/>.
    /// </summary>
    const string AcidSystem = "meitou_acid_rain_sizzle";

    /// <summary>
    /// Meitou's sizzle of a drop of acid rain, from the game's own materials: a curl of smoke (<c>Acid-burn01</c>, the game's acid burn) rising
    /// at 5 units a second and widening as it fades in and out over 0.7 s, and a faint small puff (<c>kenshi_smoke2_add</c>, at 0.6 at most: a dense blob at full, too faint at 0.4) rising at 3 for 0.5 s.
    /// Sizes at a foot splash's scale, as the splashes'.
    /// </summary>
    const string AcidScript = """
        system meitou_acid_rain_sizzle
        {
            technique wisp
            {
                visual_particle_quota 1
                material Acid-burn01
                default_particle_width 6
                default_particle_height 6
                default_particle_depth 6
                renderer Billboard
                {
                    billboard_origin bottom_center
                    billboard_rotation_type vertex
                }
                emitter Point wisp
                {
                    emission_rate 1
                    time_to_live 0.7
                    velocity 5
                    direction 0 1 0
                    duration 0.1
                    force_emission true
                }
                affector Scale wispgrow
                {
                    xyz_scale 6
                }
                affector Colour wispfade
                {
                    time_colour 0 0 0 0 0
                    time_colour 0.25 1 1 1 1
                    time_colour 1 0 0 0 0
                }
            }
            technique puff
            {
                visual_particle_quota 1
                material kenshi_smoke2_add
                default_particle_width 4
                default_particle_height 4
                default_particle_depth 4
                renderer Billboard
                {
                    billboard_rotation_type vertex
                }
                emitter Point puff
                {
                    emission_rate 1
                    time_to_live 0.5
                    velocity 3
                    direction 0 1 0
                    duration 0.1
                    force_emission true
                }
                affector Scale puffgrow
                {
                    xyz_scale 8
                }
                affector Colour pufffade
                {
                    time_colour 0 0.3 0.3 0.3 0.3
                    time_colour 0.2 0.6 0.6 0.6 0.6
                    time_colour 1 0 0 0 0
                }
            }
        }
        """;

    /// <summary>
    /// Meitou's splash of a drop on open water, from the game's own materials: a flat ring of foam (<c>Wade-base</c>, the wading foam) lying on the
    /// water and widening as it fades over 0.6 s, a thin jet thrown up from the middle (<c>Kenshi-rainsplash_Basepart</c>, the game's unused
    /// rain-splash column) for 0.25 s, and a small crown (<c>Footsplash[A]</c>) for 0.2 s. Sizes at a foot splash's scale, as the ground's.
    /// </summary>
    const string WaterScript = """
        system meitou_rain_water_splash
        {
            technique ring
            {
                visual_particle_quota 1
                material Wade-base
                default_particle_width 8
                default_particle_height 8
                default_particle_depth 8
                renderer Billboard
                {
                    billboard_type perpendicular_common
                    billboard_rotation_type vertex
                    common_direction 0 1 0
                    common_up_vector 0 0 1
                }
                emitter Point ring
                {
                    emission_rate 1
                    time_to_live 0.6
                    velocity 0
                    duration 0.1
                    force_emission true
                }
                affector Scale ringgrow
                {
                    xyz_scale 16
                }
                affector Colour ringfade
                {
                    time_colour 0 1 1 1 1
                    time_colour 0.3 0.6 0.6 0.6 1
                    time_colour 1 0 0 0 0
                }
            }
            technique jet
            {
                visual_particle_quota 1
                material Kenshi-rainsplash_Basepart
                default_particle_width 2.5
                default_particle_height 9
                default_particle_depth 2.5
                renderer Billboard
                {
                    billboard_origin bottom_center
                }
                emitter Point jet
                {
                    emission_rate 1
                    time_to_live 0.25
                    velocity 0
                    duration 0.1
                    force_emission true
                }
                affector Colour jetfade
                {
                    time_colour 0 1 1 1 1
                    time_colour 1 0 0 0 0
                }
            }
            technique crown
            {
                visual_particle_quota 1
                material Footsplash[A]
                default_particle_width 6
                default_particle_height 6
                default_particle_depth 6
                renderer Billboard
                {
                    billboard_origin bottom_center
                    billboard_rotation_type vertex
                }
                emitter Point crown
                {
                    emission_rate 1
                    time_to_live 0.2
                    velocity 0
                    duration 0.1
                    force_emission true
                }
                affector Colour crownfade
                {
                    time_colour 0 1 1 1 1
                    time_colour 0.6 1 1 1 0.5
                    time_colour 1 0 0 0 0
                }
            }
        }
        """;

    /// <summary>
    /// Splashes a second per point of rain level (0..100): 4000 a second in a full storm, 1600 in full light rain (up to <see cref="MaxPerSecond"/>;
    /// four times the first long-range count, at the owner's word, the splashes being drawn in batches).
    /// </summary>
    const float PerRain = 40;

    /// <summary>
    /// How far out the drops land: the eye's distance from its target times <see cref="RangePerDistance"/>, within these (150 to 800 m; at ground
    /// level 150 m: the owner asked for a much longer range than the few metres round the camera).
    /// </summary>
    const float MinRange = 1500, MaxRange = 8000;

    /// <summary>
    /// The range per unit of the eye's distance from its target.
    /// </summary>
    const float RangePerDistance = 3;

    /// <summary>
    /// The fan's half-angle either side of the camera's heading, degrees (wider than the view, which turns while they live).
    /// </summary>
    const float HalfFan = 80;

    /// <summary>
    /// A splash's growth with its distance from the eye: past <see cref="GrowthFrom"/>, its size times (distance / <see cref="GrowthFrom"/>) to
    /// <see cref="GrowthPower"/>, a little under 1, so on screen it shrinks slowly with the distance (1: one size on screen; 0: true size, under a
    /// pixel far off).
    /// </summary>
    const float GrowthFrom = 400, GrowthPower = 0.75f;

    /// <summary>
    /// The eye's distance from its target beyond which no splashes are made (600 m).
    /// </summary>
    const float MaxEyeDistance = 6000;

    /// <summary>
    /// A splash's size against the foot splash's, on the ground and on the water: a quarter of a foot splash (a drop's true size, a
    /// tenth, was under a pixel at the game's camera distances; **Observed**, test runs at a boom of 500, 1500 and 2000). The owner chose this
    /// look back (f7d78ce48's) after trying smaller and dimmer ones.
    /// </summary>
    const float GroundSize = 0.25f, WaterSize = 0.35f;

    /// <summary>
    /// The colour the splashes take in place of the crown textures' white (a burst's recolour): a cool grey, the same by day and night (the
    /// rain's own grey and night dimming left them unseen; 0.55, 0.57, 0.6 a touch too white: 5 % less, owner).
    /// </summary>
    static readonly Vector3 Grey = new(0.5225f, 0.5415f, 0.57f);

    /// <summary>
    /// The colour the acid rain's sizzles take: a grey turning faintly yellow-green, about as bright as the splashes' grey.
    /// </summary>
    static readonly Vector3 AcidTint = new(0.55f, 0.6f, 0.45f);

    /// <summary>
    /// The most splashes started in one frame (a stall does not throw a crowd at once).
    /// </summary>
    const int MaxPerFrame = 160;

    /// <summary>
    /// The most splashes a second (each is a particle unit of its own).
    /// </summary>
    const float MaxPerSecond = 4800;

    /// <summary>
    /// The longest frame step the spawn clock takes, seconds.
    /// </summary>
    const float MaxStep = 0.1f;

    /// <summary>
    /// The height above a point the building hull test is made at.
    /// </summary>
    const float HullTestHeight = 2;

    /// <summary>
    /// What the rain meets first round the camera: hides the camera rain's drops under an overhang.
    /// </summary>
    readonly RainCover _cover = new();

    /// <summary>
    /// The live splashes, animated here and drawn in one batch per technique.
    /// </summary>
    readonly SplashSprites _sprites = new();

    /// <summary>
    /// The splashes owed but not yet started (the fraction carried from frame to frame).
    /// </summary>
    float _owed;

    /// <summary>
    /// The timestamp of the last <see cref="Update"/>; 0 before the first.
    /// </summary>
    long _last;

    /// <summary>
    /// Whether the splash system's burst group was made (its textures start decoding then).
    /// </summary>
    bool _prepared;

    /// <summary>
    /// Once a frame: ages the live splashes, starts those the rain at the camera owes since the last frame and hands the renderer their sprites.
    /// </summary>
    internal void Update(ParticleRenderer particles)
    {
        float seconds = Step();
        _sprites.Advance(seconds);
        Spawn(particles, seconds);
        _sprites.Fill(particles.Sprites);
    }

    /// <summary>
    /// Starts the splashes the rain at the camera owes since the last frame (none without rain or with the camera far off).
    /// </summary>
    void Spawn(ParticleRenderer particles, float seconds)
    {
        float rain = host.ActiveWeather?.State.Rain ?? 0;
        var target = host.Camera.Target;
        float distance = Vector3.Distance(host.Camera.Eye, target);
        if (rain <= 0 || distance > MaxEyeDistance)
        {
            _owed = 0;
            return;
        }

        if (!_prepared || particles.Library.FindSystem(WaterSystem) is null || particles.Library.FindSystem(AcidSystem) is null)
            Prepare(particles);
        if (host.ActiveObjects is { } objects) _cover.Update(host.Camera.Eye, objects);
        particles.RainCovered ??= _cover.Covered;

        _owed += Math.Min(rain * PerRain, MaxPerSecond) * seconds;
        int count = Math.Min((int)_owed, MaxPerFrame);
        _owed -= (int)_owed;
        var fan = Fan.Of(host.Camera.Eye, target, distance);
        bool acid = host.ActiveWeather?.State.Weather.AffectType == WeatherAffecting.Acid;
        for (int i = 0; i < count; i++) Splash(particles, fan, acid);
    }

    /// <summary>
    /// Adds <see cref="WaterScript"/> and <see cref="AcidScript"/> to the particle library (once a renderer) and makes the splash systems' burst
    /// groups (never played), so their textures start decoding.
    /// </summary>
    void Prepare(ParticleRenderer particles)
    {
        if (particles.Library.FindSystem(WaterSystem) is null) particles.Library.AddScript(WaterScript, "meitou_rain_water_splash.pu");
        if (particles.Library.FindSystem(AcidSystem) is null) particles.Library.AddScript(AcidScript, "meitou_acid_rain_sizzle.pu");
        particles.PrepareBursts(System, WaterSystem, AcidSystem);
        _prepared = true;
    }

    /// <summary>
    /// The seconds since the last update, capped at <see cref="MaxStep"/> (0 the first time).
    /// </summary>
    float Step()
    {
        long now = Stopwatch.GetTimestamp();
        float seconds = _last == 0 ? 0 : Math.Clamp((now - _last) / (float)Stopwatch.Frequency, 0, MaxStep);
        _last = now;
        return seconds;
    }

    /// <summary>
    /// Where the drops land this frame: from the ground under <see cref="Eye"/> out to <see cref="Range"/>, within <see cref="HalfFan"/> of the
    /// camera's <see cref="Heading"/> (radians, in the xz plane).
    /// </summary>
    readonly record struct Fan(Vector3 Eye, float Heading, float Range)
    {
        /// <summary>
        /// The fan for an eye looking at <paramref name="target"/>, <paramref name="distance"/> from it.
        /// </summary>
        public static Fan Of(Vector3 eye, Vector3 target, float distance)
        {
            float heading = MathF.Atan2(target.Z - eye.Z, target.X - eye.X);
            float range = Math.Clamp(distance * RangePerDistance, MinRange, MaxRange);
            return new Fan(eye, heading, range);
        }
    }

    /// <summary>
    /// The highest surface the rain meets at (<paramref name="x"/>, <paramref name="z"/>): the terrain, the water above it, or a building's floors
    /// and roofs or a map feature's top where they stand higher, an overhang included
    /// (<see cref="Rendering.Objects.WorldObjectRenderer.CoverTopAt"/>), and whether it is the water; null where the terrain is not loaded.
    /// </summary>
    (Vector3 At, bool Water)? Surface(float x, float z)
    {
        float ground = host.Gpu.Terrain.HeightAt(x, z);
        if (!float.IsFinite(ground)) return null;

        float top = Math.Max(ground, WorldWater.Height);
        bool water = WorldWater.Height > ground;
        if (host.ActiveObjects?.CoverTopAt(x, z) is { } solid && solid > top)
        {
            top = solid;
            water = false;
        }

        return (new Vector3(x, top, z), water);
    }

    /// <summary>
    /// One drop at a random place in the fan (its distance uniform, so they are thicker near the camera and about as thick on screen far off), on
    /// the highest surface there (<see cref="Surface"/>), grown with its distance from the eye; none inside a building (on a floor under its
    /// roof) or where the terrain is not loaded; in <paramref name="acid"/> rain a sizzle of smoke (<see cref="AcidSystem"/>) instead.
    /// </summary>
    void Splash(ParticleRenderer particles, Fan fan, bool acid)
    {
        float angle = fan.Heading + ((Random.Shared.NextSingle() * 2 - 1) * HalfFan * MathF.PI / 180);
        float reach = fan.Range * Random.Shared.NextSingle();
        float x = fan.Eye.X + (reach * MathF.Cos(angle)), z = fan.Eye.Z + (reach * MathF.Sin(angle));
        if (Surface(x, z) is not { } surface) return;

        var (at, water) = surface;
        if (host.ActiveObjects?.InteriorAt(at + new Vector3(0, HullTestHeight, 0)) is not null) return;

        float growth = MathF.Pow(Math.Max(1, Vector3.Distance(fan.Eye, at) / GrowthFrom), GrowthPower);
        float size = (water ? WaterSize : GroundSize) * growth;
        if (acid) _sprites.Add(particles.Library, AcidSystem, at, size, AcidTint);
        else _sprites.Add(particles.Library, water ? WaterSystem : System, at, size, Grey);
    }
}
