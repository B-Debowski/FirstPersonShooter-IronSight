using System.Collections.Generic;
using UnityEngine;

namespace IronSight.Weapons
{
    public enum WeaponId : byte
    {
        Pistol = 0,
        HeavyPistol = 1,
        SMG = 2,
        BurstSMG = 3,
        Shotgun = 4,
        AutoShotgun = 5,
        AssaultRifle = 6,
        LMG = 7,
        DMR = 8,
        Sniper = 9,
        Katana = 10,
        RPG = 11
    }

    public sealed class WeaponSpec
    {
        public WeaponId Id;
        public string DisplayName;
        public string ShortTag;
        public int BaseDamage;
        public float FireInterval;
        public bool IsAutomatic;
        public bool IsMelee;
        public bool IsProjectile;
        public float ProjectileSpeed;
        public float ExplosionRadius;
        public int MagazineSize;
        public int StartReserveAmmo;
        public float ReloadDuration;
        public float BaseSpread;
        public float AdsSpreadMultiplier;
        public int PelletsPerShot;
        public float MaxRange;
        public float FalloffStart;
        public float FalloffEnd;
        public float FalloffMinFactor;
        public float MoveSpeedMultiplier;
        public float AdsFov;
        public float RecoilPitch;
        public float RecoilYaw;
        public bool HasSniperScope;
        public Color AccentColor;

        public int HeadshotDamage => BaseDamage * 2;
    }

    /// <summary>
    /// Single source of truth for all 10 weapons, range/falloff curves, and Gun Game progression.
    /// Headshot damage is strictly 2x Body Damage at every distance.
    /// </summary>
    public static class WeaponDatabase
    {
        public const float HeadshotDamageMultiplier = 2.0f;

        /// <summary>
        /// Ordered 10-weapon ladder for Gun Game mode (one kill advances to the next weapon).
        /// </summary>
        public static readonly WeaponId[] GunGameOrder =
        {
            WeaponId.Pistol,
            WeaponId.HeavyPistol,
            WeaponId.SMG,
            WeaponId.BurstSMG,
            WeaponId.Shotgun,
            WeaponId.AutoShotgun,
            WeaponId.AssaultRifle,
            WeaponId.LMG,
            WeaponId.DMR,
            WeaponId.Sniper
        };

        private static readonly Dictionary<WeaponId, WeaponSpec> Specs = new Dictionary<WeaponId, WeaponSpec>
        {
            {
                WeaponId.Pistol,
                new WeaponSpec
                {
                    Id = WeaponId.Pistol,
                    DisplayName = "Sidearm P9",
                    ShortTag = "PISTOL",
                    BaseDamage = 20, // Head: 40
                    FireInterval = 0.21f,
                    IsAutomatic = false,
                    MagazineSize = 12,
                    StartReserveAmmo = 60,
                    ReloadDuration = 1.15f,
                    BaseSpread = 0.008f,
                    AdsSpreadMultiplier = 0.22f,
                    PelletsPerShot = 1,
                    MaxRange = 65f,
                    FalloffStart = 18f,
                    FalloffEnd = 55f,
                    FalloffMinFactor = 0.50f,
                    MoveSpeedMultiplier = 1.04f,
                    AdsFov = 58f,
                    RecoilPitch = 1.7f,
                    RecoilYaw = 0.45f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.55f, 0.78f, 1.0f)
                }
            },
            {
                WeaponId.HeavyPistol,
                new WeaponSpec
                {
                    Id = WeaponId.HeavyPistol,
                    DisplayName = "Deagle .50",
                    ShortTag = "DEAGLE",
                    BaseDamage = 38, // Head: 76
                    FireInterval = 0.40f,
                    IsAutomatic = false,
                    MagazineSize = 7,
                    StartReserveAmmo = 35,
                    ReloadDuration = 1.35f,
                    BaseSpread = 0.010f,
                    AdsSpreadMultiplier = 0.18f,
                    PelletsPerShot = 1,
                    MaxRange = 80f,
                    FalloffStart = 22f,
                    FalloffEnd = 65f,
                    FalloffMinFactor = 0.55f,
                    MoveSpeedMultiplier = 1.01f,
                    AdsFov = 56f,
                    RecoilPitch = 3.6f,
                    RecoilYaw = 0.85f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.95f, 0.82f, 0.35f)
                }
            },
            {
                WeaponId.SMG,
                new WeaponSpec
                {
                    Id = WeaponId.SMG,
                    DisplayName = "Kestrel SMG",
                    ShortTag = "SMG",
                    BaseDamage = 14, // Head: 28
                    FireInterval = 0.068f,
                    IsAutomatic = true,
                    MagazineSize = 36,
                    StartReserveAmmo = 144,
                    ReloadDuration = 1.45f,
                    BaseSpread = 0.022f,
                    AdsSpreadMultiplier = 0.28f,
                    PelletsPerShot = 1,
                    MaxRange = 52f,
                    FalloffStart = 14f,
                    FalloffEnd = 42f,
                    FalloffMinFactor = 0.42f,
                    MoveSpeedMultiplier = 1.05f,
                    AdsFov = 54f,
                    RecoilPitch = 0.90f,
                    RecoilYaw = 0.60f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.25f, 0.95f, 0.75f)
                }
            },
            {
                WeaponId.BurstSMG,
                new WeaponSpec
                {
                    Id = WeaponId.BurstSMG,
                    DisplayName = "Vector-9 PDW",
                    ShortTag = "PDW",
                    BaseDamage = 17, // Head: 34
                    FireInterval = 0.060f,
                    IsAutomatic = true,
                    MagazineSize = 30,
                    StartReserveAmmo = 150,
                    ReloadDuration = 1.35f,
                    BaseSpread = 0.017f,
                    AdsSpreadMultiplier = 0.24f,
                    PelletsPerShot = 1,
                    MaxRange = 58f,
                    FalloffStart = 16f,
                    FalloffEnd = 46f,
                    FalloffMinFactor = 0.45f,
                    MoveSpeedMultiplier = 1.06f,
                    AdsFov = 54f,
                    RecoilPitch = 0.82f,
                    RecoilYaw = 0.48f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.32f, 0.78f, 1.0f)
                }
            },
            {
                WeaponId.Shotgun,
                new WeaponSpec
                {
                    Id = WeaponId.Shotgun,
                    DisplayName = "Breacher-12",
                    ShortTag = "SHOTGUN",
                    BaseDamage = 15, // 9 pellets = 135 body max, 270 head max (close range!)
                    FireInterval = 0.76f,
                    IsAutomatic = false,
                    MagazineSize = 6,
                    StartReserveAmmo = 30,
                    ReloadDuration = 1.95f,
                    BaseSpread = 0.072f,
                    AdsSpreadMultiplier = 0.62f,
                    PelletsPerShot = 9,
                    MaxRange = 18f,
                    FalloffStart = 6f,
                    FalloffEnd = 15f,
                    FalloffMinFactor = 0.25f,
                    MoveSpeedMultiplier = 0.96f,
                    AdsFov = 58f,
                    RecoilPitch = 4.2f,
                    RecoilYaw = 1.2f,
                    HasSniperScope = false,
                    AccentColor = new Color(1.0f, 0.32f, 0.28f)
                }
            },
            {
                WeaponId.AutoShotgun,
                new WeaponSpec
                {
                    Id = WeaponId.AutoShotgun,
                    DisplayName = "Sweeper-12",
                    ShortTag = "AUTOSHOT",
                    BaseDamage = 11, // 8 pellets = 88 body max, 176 head max
                    FireInterval = 0.36f,
                    IsAutomatic = true,
                    MagazineSize = 12,
                    StartReserveAmmo = 48,
                    ReloadDuration = 2.05f,
                    BaseSpread = 0.078f,
                    AdsSpreadMultiplier = 0.65f,
                    PelletsPerShot = 8,
                    MaxRange = 18f,
                    FalloffStart = 5f,
                    FalloffEnd = 15f,
                    FalloffMinFactor = 0.25f,
                    MoveSpeedMultiplier = 0.94f,
                    AdsFov = 58f,
                    RecoilPitch = 3.1f,
                    RecoilYaw = 1.1f,
                    HasSniperScope = false,
                    AccentColor = new Color(1.0f, 0.45f, 0.20f)
                }
            },
            {
                WeaponId.AssaultRifle,
                new WeaponSpec
                {
                    Id = WeaponId.AssaultRifle,
                    DisplayName = "VX-47 Carbine",
                    ShortTag = "RIFLE",
                    BaseDamage = 24, // Head: 48
                    FireInterval = 0.10f,
                    IsAutomatic = true,
                    MagazineSize = 30,
                    StartReserveAmmo = 120,
                    ReloadDuration = 1.75f,
                    BaseSpread = 0.013f,
                    AdsSpreadMultiplier = 0.20f,
                    PelletsPerShot = 1,
                    MaxRange = 115f,
                    FalloffStart = 26f,
                    FalloffEnd = 85f,
                    FalloffMinFactor = 0.45f,
                    MoveSpeedMultiplier = 0.96f,
                    AdsFov = 45f,
                    RecoilPitch = 1.30f,
                    RecoilYaw = 0.55f,
                    HasSniperScope = false,
                    AccentColor = new Color(1.0f, 0.65f, 0.2f)
                }
            },
            {
                WeaponId.LMG,
                new WeaponSpec
                {
                    Id = WeaponId.LMG,
                    DisplayName = "Titan LMG",
                    ShortTag = "LMG",
                    BaseDamage = 21, // Head: 42
                    FireInterval = 0.088f,
                    IsAutomatic = true,
                    MagazineSize = 65,
                    StartReserveAmmo = 195,
                    ReloadDuration = 2.35f,
                    BaseSpread = 0.018f,
                    AdsSpreadMultiplier = 0.28f,
                    PelletsPerShot = 1,
                    MaxRange = 105f,
                    FalloffStart = 24f,
                    FalloffEnd = 80f,
                    FalloffMinFactor = 0.48f,
                    MoveSpeedMultiplier = 0.87f,
                    AdsFov = 48f,
                    RecoilPitch = 1.15f,
                    RecoilYaw = 0.65f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.55f, 0.85f, 0.30f)
                }
            },
            {
                WeaponId.DMR,
                new WeaponSpec
                {
                    Id = WeaponId.DMR,
                    DisplayName = "Valkyrie DMR",
                    ShortTag = "DMR",
                    BaseDamage = 42, // Head: 84
                    FireInterval = 0.32f,
                    IsAutomatic = false,
                    MagazineSize = 12,
                    StartReserveAmmo = 48,
                    ReloadDuration = 1.90f,
                    BaseSpread = 0.008f,
                    AdsSpreadMultiplier = 0.08f,
                    PelletsPerShot = 1,
                    MaxRange = 140f,
                    FalloffStart = 45f,
                    FalloffEnd = 115f,
                    FalloffMinFactor = 0.70f,
                    MoveSpeedMultiplier = 0.92f,
                    AdsFov = 36f,
                    RecoilPitch = 2.6f,
                    RecoilYaw = 0.50f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.45f, 0.58f, 1.0f)
                }
            },
            {
                WeaponId.Sniper,
                new WeaponSpec
                {
                    Id = WeaponId.Sniper,
                    DisplayName = "Longshot Mk.II",
                    ShortTag = "SNIPER",
                    BaseDamage = 68, // Head: 136 (1-tap kill at ANY range!)
                    FireInterval = 1.08f,
                    IsAutomatic = false,
                    MagazineSize = 5,
                    StartReserveAmmo = 25,
                    ReloadDuration = 2.20f,
                    BaseSpread = 0.015f,
                    AdsSpreadMultiplier = 0.01f,
                    PelletsPerShot = 1,
                    MaxRange = 260f,
                    FalloffStart = 260f,
                    FalloffEnd = 260f,
                    FalloffMinFactor = 1.0f,
                    MoveSpeedMultiplier = 0.89f,
                    AdsFov = 20f,
                    RecoilPitch = 4.8f,
                    RecoilYaw = 0.75f,
                    HasSniperScope = true,
                    AccentColor = new Color(0.85f, 0.45f, 1.0f)
                }
            },
            {
                WeaponId.Katana,
                new WeaponSpec
                {
                    Id = WeaponId.Katana,
                    DisplayName = "Oni Katana",
                    ShortTag = "KATANA",
                    BaseDamage = 35, // 35 x 3 = 105 (kills in 3 hits; 70 headshot = 2 hits!)
                    FireInterval = 0.38f,
                    IsAutomatic = false,
                    IsMelee = true,
                    MagazineSize = 1,
                    StartReserveAmmo = 999,
                    ReloadDuration = 0.5f,
                    BaseSpread = 0f,
                    AdsSpreadMultiplier = 1f,
                    PelletsPerShot = 1,
                    MaxRange = 3.6f,
                    FalloffStart = 3.6f,
                    FalloffEnd = 3.6f,
                    FalloffMinFactor = 1.0f,
                    MoveSpeedMultiplier = 1.42f,
                    AdsFov = 72f,
                    RecoilPitch = 1.2f,
                    RecoilYaw = 1.0f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.95f, 0.22f, 0.26f)
                }
            },
            {
                WeaponId.RPG,
                new WeaponSpec
                {
                    Id = WeaponId.RPG,
                    DisplayName = "RPG-7V Launcher",
                    ShortTag = "RPG",
                    BaseDamage = 135, // Head/Direct hit: 270; huge splash radius!
                    FireInterval = 1.65f,
                    IsAutomatic = false,
                    IsMelee = false,
                    IsProjectile = true,
                    ProjectileSpeed = 30.0f,
                    ExplosionRadius = 8.2f,
                    MagazineSize = 1,
                    StartReserveAmmo = 6,
                    ReloadDuration = 2.45f,
                    BaseSpread = 0.004f,
                    AdsSpreadMultiplier = 0.15f,
                    PelletsPerShot = 1,
                    MaxRange = 220f,
                    FalloffStart = 220f,
                    FalloffEnd = 220f,
                    FalloffMinFactor = 1.0f,
                    MoveSpeedMultiplier = 0.84f,
                    AdsFov = 50f,
                    RecoilPitch = 6.5f,
                    RecoilYaw = 1.1f,
                    HasSniperScope = false,
                    AccentColor = new Color(1.0f, 0.38f, 0.10f)
                }
            }
        };

        public static WeaponSpec Get(WeaponId id)
        {
            return Specs.TryGetValue(id, out WeaponSpec spec) ? spec : Specs[WeaponId.Pistol];
        }

        public static IEnumerable<WeaponSpec> All() => Specs.Values;

        public static int ComputeDamage(WeaponId id, bool isHeadshot, float distance = 0f)
        {
            WeaponSpec spec = Get(id);
            float factor = 1.0f;
            if (distance > spec.FalloffStart && spec.FalloffEnd > spec.FalloffStart)
            {
                float t = Mathf.Clamp01((distance - spec.FalloffStart) / (spec.FalloffEnd - spec.FalloffStart));
                factor = Mathf.Lerp(1.0f, spec.FalloffMinFactor, t);
            }

            int bodyDmg = Mathf.Max(1, Mathf.RoundToInt(spec.BaseDamage * factor));
            return isHeadshot ? bodyDmg * 2 : bodyDmg;
        }
    }
}
