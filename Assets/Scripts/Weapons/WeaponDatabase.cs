using System.Collections.Generic;
using UnityEngine;

namespace IronSight.Weapons
{
    public enum WeaponId : byte
    {
        Pistol = 0,
        SMG = 1,
        AssaultRifle = 2,
        Shotgun = 3,
        Sniper = 4
    }

    public sealed class WeaponSpec
    {
        public WeaponId Id;
        public string DisplayName;
        public string ShortTag;
        public int BaseDamage;
        public float FireInterval;
        public bool IsAutomatic;
        public int MagazineSize;
        public int StartReserveAmmo;
        public float ReloadDuration;
        public float BaseSpread;
        public float AdsSpreadMultiplier;
        public int PelletsPerShot;
        public float MaxRange;
        public float MoveSpeedMultiplier;
        public float AdsFov;
        public float RecoilPitch;
        public float RecoilYaw;
        public bool HasSniperScope;
        public Color AccentColor;

        public int HeadshotDamage => BaseDamage * 2;
    }

    /// <summary>
    /// Single source of truth for all weapon ballistics, damage, and handling stats.
    /// Headshot damage is strictly 2x BaseDamage across all weapons.
    /// </summary>
    public static class WeaponDatabase
    {
        public const float HeadshotDamageMultiplier = 2.0f;

        private static readonly Dictionary<WeaponId, WeaponSpec> Specs = new Dictionary<WeaponId, WeaponSpec>
        {
            {
                WeaponId.Pistol,
                new WeaponSpec
                {
                    Id = WeaponId.Pistol,
                    DisplayName = "Sidearm P9",
                    ShortTag = "PISTOL",
                    BaseDamage = 20, // Headshot: 40
                    FireInterval = 0.21f,
                    IsAutomatic = false,
                    MagazineSize = 12,
                    StartReserveAmmo = 60,
                    ReloadDuration = 1.15f,
                    BaseSpread = 0.008f,
                    AdsSpreadMultiplier = 0.22f,
                    PelletsPerShot = 1,
                    MaxRange = 95f,
                    MoveSpeedMultiplier = 1.03f,
                    AdsFov = 58f,
                    RecoilPitch = 1.8f,
                    RecoilYaw = 0.45f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.55f, 0.78f, 1.0f)
                }
            },
            {
                WeaponId.SMG,
                new WeaponSpec
                {
                    Id = WeaponId.SMG,
                    DisplayName = "Kestrel SMG",
                    ShortTag = "SMG",
                    BaseDamage = 14, // Headshot: 28
                    FireInterval = 0.068f,
                    IsAutomatic = true,
                    MagazineSize = 36,
                    StartReserveAmmo = 144,
                    ReloadDuration = 1.45f,
                    BaseSpread = 0.022f,
                    AdsSpreadMultiplier = 0.28f,
                    PelletsPerShot = 1,
                    MaxRange = 70f,
                    MoveSpeedMultiplier = 1.05f,
                    AdsFov = 54f,
                    RecoilPitch = 0.95f,
                    RecoilYaw = 0.65f,
                    HasSniperScope = false,
                    AccentColor = new Color(0.25f, 0.95f, 0.75f)
                }
            },
            {
                WeaponId.AssaultRifle,
                new WeaponSpec
                {
                    Id = WeaponId.AssaultRifle,
                    DisplayName = "VX-47 Carbine",
                    ShortTag = "RIFLE",
                    BaseDamage = 22, // Headshot: 44
                    FireInterval = 0.10f,
                    IsAutomatic = true,
                    MagazineSize = 30,
                    StartReserveAmmo = 120,
                    ReloadDuration = 1.75f,
                    BaseSpread = 0.013f,
                    AdsSpreadMultiplier = 0.20f,
                    PelletsPerShot = 1,
                    MaxRange = 130f,
                    MoveSpeedMultiplier = 0.96f,
                    AdsFov = 45f,
                    RecoilPitch = 1.35f,
                    RecoilYaw = 0.55f,
                    HasSniperScope = false,
                    AccentColor = new Color(1.0f, 0.65f, 0.2f)
                }
            },
            {
                WeaponId.Shotgun,
                new WeaponSpec
                {
                    Id = WeaponId.Shotgun,
                    DisplayName = "Breacher-12",
                    ShortTag = "SHOTGUN",
                    BaseDamage = 13, // 8 pellets = 104 body max, 208 headshot max
                    FireInterval = 0.78f,
                    IsAutomatic = false,
                    MagazineSize = 6,
                    StartReserveAmmo = 30,
                    ReloadDuration = 2.0f,
                    BaseSpread = 0.058f,
                    AdsSpreadMultiplier = 0.60f,
                    PelletsPerShot = 8,
                    MaxRange = 36f,
                    MoveSpeedMultiplier = 0.95f,
                    AdsFov = 58f,
                    RecoilPitch = 4.2f,
                    RecoilYaw = 1.2f,
                    HasSniperScope = false,
                    AccentColor = new Color(1.0f, 0.32f, 0.28f)
                }
            },
            {
                WeaponId.Sniper,
                new WeaponSpec
                {
                    Id = WeaponId.Sniper,
                    DisplayName = "Longshot Mk.II",
                    ShortTag = "SNIPER",
                    BaseDamage = 65, // Headshot: 130 (1-tap kill)
                    FireInterval = 1.10f,
                    IsAutomatic = false,
                    MagazineSize = 5,
                    StartReserveAmmo = 25,
                    ReloadDuration = 2.25f,
                    BaseSpread = 0.016f,
                    AdsSpreadMultiplier = 0.01f,
                    PelletsPerShot = 1,
                    MaxRange = 220f,
                    MoveSpeedMultiplier = 0.89f,
                    AdsFov = 20f,
                    RecoilPitch = 5.0f,
                    RecoilYaw = 0.8f,
                    HasSniperScope = true,
                    AccentColor = new Color(0.85f, 0.45f, 1.0f)
                }
            }
        };

        public static WeaponSpec Get(WeaponId id)
        {
            return Specs.TryGetValue(id, out WeaponSpec spec) ? spec : Specs[WeaponId.Pistol];
        }

        public static IEnumerable<WeaponSpec> All() => Specs.Values;

        public static int ComputeDamage(WeaponId id, bool isHeadshot)
        {
            WeaponSpec spec = Get(id);
            return isHeadshot
                ? Mathf.RoundToInt(spec.BaseDamage * HeadshotDamageMultiplier)
                : spec.BaseDamage;
        }
    }
}
