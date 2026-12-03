using System;
using System.Collections.Generic;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Core
{
    public sealed class WeaponSkinSpec
    {
        public string Id;
        public string DisplayName;
        public string Rarity;
        public int Price;
        public Color PrimaryTint;
        public Color SecondaryTint;
        public Color AccentEmission;
        public float Metallic;
        public float Smoothness;
    }

    public sealed class CharacterSkinSpec
    {
        public string Id;
        public string DisplayName;
        public string Rarity;
        public int Price;
        public Color TorsoColor;
        public Color LimbColor;
        public Color HelmetColor;
        public Color AccentColor;
        public bool IsCowCostume;
        public bool IsCircuitSuit;
        public float Metallic;
    }

    public sealed class CosmeticSpec
    {
        public string Id;
        public string DisplayName;
        public string Rarity;
        public int Price;
        public Color PrimaryColor;
        public Color AccentColor;
        public bool Emissive;
    }

    /// <summary>
    /// Manages player coins ($), match win rewards (+50$), promo code redemption (SHOGUN1000 -> +1000$),
    /// weapon skins, character skins (including Cow Costume), hats, and glasses.
    /// </summary>
    public static class EconomyManager
    {
        public const int WinRewardCoins = 50;
        public const string PromoCode1000 = "SHOGUN1000";
        public const int PromoRewardCoins = 1000;

        private const string KeyCoins = "IS_Coins";
        private const string KeyEquippedSkin = "IS_EquippedSkin";
        private const string KeyUnlockedPrefix = "IS_SkinOwned_";
        private const string KeyPromoPrefix = "IS_PromoUsed_";

        private const string KeyEquippedCharSkin = "IS_EquippedCharSkin";
        private const string KeyEquippedHat = "IS_EquippedHat";
        private const string KeyEquippedGlasses = "IS_EquippedGlasses";
        private const string KeyCharOwnedPrefix = "IS_CharOwned_";
        private const string KeyHatOwnedPrefix = "IS_HatOwned_";
        private const string KeyGlassesOwnedPrefix = "IS_GlassesOwned_";

        public static readonly List<WeaponSkinSpec> Skins = new List<WeaponSkinSpec>
        {
            new WeaponSkinSpec
            {
                Id = "default",
                DisplayName = "Standard Issue",
                Rarity = "Starter",
                Price = 0,
                PrimaryTint = new Color(0.28f, 0.30f, 0.34f),
                SecondaryTint = new Color(0.14f, 0.15f, 0.17f),
                AccentEmission = Color.clear,
                Metallic = 0.72f,
                Smoothness = 0.55f
            },
            new WeaponSkinSpec
            {
                Id = "desert_sand",
                DisplayName = "Desert Ronin",
                Rarity = "Common (20 wins)",
                Price = 1000,
                PrimaryTint = new Color(0.74f, 0.62f, 0.42f),
                SecondaryTint = new Color(0.32f, 0.25f, 0.17f),
                AccentEmission = new Color(0.45f, 0.32f, 0.10f),
                Metallic = 0.35f,
                Smoothness = 0.42f
            },
            new WeaponSkinSpec
            {
                Id = "arctic_frost",
                DisplayName = "Arctic Wolf",
                Rarity = "Common (25 wins)",
                Price = 1250,
                PrimaryTint = new Color(0.86f, 0.91f, 0.96f),
                SecondaryTint = new Color(0.24f, 0.34f, 0.46f),
                AccentEmission = new Color(0.12f, 0.48f, 0.72f),
                Metallic = 0.45f,
                Smoothness = 0.68f
            },
            new WeaponSkinSpec
            {
                Id = "jade_bamboo",
                DisplayName = "Jade Bamboo",
                Rarity = "Rare (45 wins)",
                Price = 2250,
                PrimaryTint = new Color(0.16f, 0.64f, 0.38f),
                SecondaryTint = new Color(0.10f, 0.24f, 0.16f),
                AccentEmission = new Color(0.10f, 0.65f, 0.32f),
                Metallic = 0.55f,
                Smoothness = 0.66f
            },
            new WeaponSkinSpec
            {
                Id = "crimson_oni",
                DisplayName = "Crimson Oni",
                Rarity = "Rare (60 wins)",
                Price = 3000,
                PrimaryTint = new Color(0.76f, 0.14f, 0.16f),
                SecondaryTint = new Color(0.09f, 0.08f, 0.10f),
                AccentEmission = new Color(0.85f, 0.15f, 0.12f),
                Metallic = 0.68f,
                Smoothness = 0.65f
            },
            new WeaponSkinSpec
            {
                Id = "sakura_blossom",
                DisplayName = "Sakura Blossom",
                Rarity = "Epic (80 wins)",
                Price = 4000,
                PrimaryTint = new Color(0.95f, 0.56f, 0.72f),
                SecondaryTint = new Color(0.24f, 0.16f, 0.24f),
                AccentEmission = new Color(0.95f, 0.45f, 0.68f),
                Metallic = 0.60f,
                Smoothness = 0.78f
            },
            new WeaponSkinSpec
            {
                Id = "neon_matrix",
                DisplayName = "Matrix Hacker",
                Rarity = "Epic (90 wins)",
                Price = 4500,
                PrimaryTint = new Color(0.08f, 0.22f, 0.14f),
                SecondaryTint = new Color(0.05f, 0.08f, 0.07f),
                AccentEmission = new Color(0.12f, 1.0f, 0.36f),
                Metallic = 0.75f,
                Smoothness = 0.80f
            },
            new WeaponSkinSpec
            {
                Id = "gold_shogun",
                DisplayName = "Gold Shogun",
                Rarity = "Legendary (100 wins)",
                Price = 5000,
                PrimaryTint = new Color(0.98f, 0.78f, 0.22f),
                SecondaryTint = new Color(0.18f, 0.14f, 0.08f),
                AccentEmission = new Color(0.90f, 0.66f, 0.12f),
                Metallic = 0.94f,
                Smoothness = 0.88f
            }
        };

        public static readonly List<CharacterSkinSpec> CharacterSkins = new List<CharacterSkinSpec>
        {
            new CharacterSkinSpec
            {
                Id = "default",
                DisplayName = "Standard Operator",
                Rarity = "Starter",
                Price = 0,
                TorsoColor = new Color(0.24f, 0.56f, 0.90f),
                LimbColor = new Color(0.14f, 0.15f, 0.17f),
                HelmetColor = new Color(0.20f, 0.45f, 0.72f),
                AccentColor = new Color(0.10f, 0.85f, 0.95f),
                Metallic = 0.25f
            },
            new CharacterSkinSpec
            {
                Id = "shadow_shinobi",
                DisplayName = "Shadow Shinobi",
                Rarity = "Common (20 wins)",
                Price = 1000,
                TorsoColor = new Color(0.09f, 0.09f, 0.11f),
                LimbColor = new Color(0.05f, 0.05f, 0.07f),
                HelmetColor = new Color(0.11f, 0.11f, 0.13f),
                AccentColor = new Color(0.95f, 0.18f, 0.20f),
                Metallic = 0.35f
            },
            new CharacterSkinSpec
            {
                Id = "cow_costume",
                DisplayName = "Cow Costume (Krowa!)",
                Rarity = "Special (30 wins)",
                Price = 1500,
                TorsoColor = new Color(0.96f, 0.95f, 0.92f),
                LimbColor = new Color(0.12f, 0.11f, 0.12f),
                HelmetColor = new Color(0.96f, 0.95f, 0.92f),
                AccentColor = new Color(0.98f, 0.66f, 0.74f),
                IsCowCostume = true,
                Metallic = 0.05f
            },
            new CharacterSkinSpec
            {
                Id = "samurai_crimson",
                DisplayName = "Crimson Samurai",
                Rarity = "Rare (40 wins)",
                Price = 2000,
                TorsoColor = new Color(0.72f, 0.13f, 0.14f),
                LimbColor = new Color(0.14f, 0.10f, 0.10f),
                HelmetColor = new Color(0.55f, 0.10f, 0.10f),
                AccentColor = new Color(0.98f, 0.78f, 0.20f),
                Metallic = 0.55f
            },
            new CharacterSkinSpec
            {
                Id = "cyber_matrix",
                DisplayName = "Matrix Hacker Suit",
                Rarity = "Rare (50 wins)",
                Price = 2500,
                TorsoColor = new Color(0.05f, 0.14f, 0.08f),
                LimbColor = new Color(0.06f, 0.08f, 0.07f),
                HelmetColor = new Color(0.06f, 0.16f, 0.09f),
                AccentColor = new Color(0.18f, 1.0f, 0.38f),
                IsCircuitSuit = true,
                Metallic = 0.60f
            },
            new CharacterSkinSpec
            {
                Id = "arctic_ghost",
                DisplayName = "Arctic Ghost",
                Rarity = "Epic (70 wins)",
                Price = 3500,
                TorsoColor = new Color(0.88f, 0.92f, 0.97f),
                LimbColor = new Color(0.68f, 0.76f, 0.84f),
                HelmetColor = new Color(0.92f, 0.95f, 0.99f),
                AccentColor = new Color(0.24f, 0.88f, 1.0f),
                Metallic = 0.35f
            },
            new CharacterSkinSpec
            {
                Id = "gold_shogun",
                DisplayName = "Golden Emperor",
                Rarity = "Legendary (90 wins)",
                Price = 4500,
                TorsoColor = new Color(0.95f, 0.74f, 0.18f),
                LimbColor = new Color(0.16f, 0.13f, 0.09f),
                HelmetColor = new Color(0.98f, 0.80f, 0.24f),
                AccentColor = new Color(1.0f, 0.90f, 0.45f),
                Metallic = 0.92f
            }
        };

        public static readonly List<CosmeticSpec> Hats = new List<CosmeticSpec>
        {
            new CosmeticSpec { Id = "none", DisplayName = "No Hat", Rarity = "Starter", Price = 0, PrimaryColor = Color.gray, AccentColor = Color.white },
            new CosmeticSpec { Id = "baseball_cap", DisplayName = "Tactical Cap", Rarity = "Common", Price = 800, PrimaryColor = new Color(0.16f, 0.22f, 0.32f), AccentColor = new Color(0.96f, 0.64f, 0.16f) },
            new CosmeticSpec { Id = "cow_ears", DisplayName = "Cow Ears & Horns", Rarity = "Fun", Price = 1000, PrimaryColor = new Color(0.96f, 0.95f, 0.92f), AccentColor = new Color(0.96f, 0.64f, 0.74f) },
            new CosmeticSpec { Id = "kasa_straw", DisplayName = "Ronin Straw Hat", Rarity = "Rare", Price = 1400, PrimaryColor = new Color(0.76f, 0.64f, 0.36f), AccentColor = new Color(0.76f, 0.16f, 0.16f) },
            new CosmeticSpec { Id = "cowboy_hat", DisplayName = "Outlaw Cowboy Hat", Rarity = "Rare", Price = 1600, PrimaryColor = new Color(0.45f, 0.26f, 0.14f), AccentColor = new Color(0.88f, 0.68f, 0.24f) },
            new CosmeticSpec { Id = "top_hat", DisplayName = "Gentleman Top Hat", Rarity = "Epic", Price = 2200, PrimaryColor = new Color(0.08f, 0.08f, 0.10f), AccentColor = new Color(0.94f, 0.74f, 0.22f) },
            new CosmeticSpec { Id = "shogun_kabuto", DisplayName = "Oni Samurai Crest", Rarity = "Epic", Price = 2800, PrimaryColor = new Color(0.18f, 0.12f, 0.14f), AccentColor = new Color(0.98f, 0.78f, 0.18f) },
            new CosmeticSpec { Id = "crown", DisplayName = "Royal Gold Crown", Rarity = "Legendary", Price = 3800, PrimaryColor = new Color(0.98f, 0.78f, 0.16f), AccentColor = new Color(0.95f, 0.18f, 0.28f), Emissive = true }
        };

        public static readonly List<CosmeticSpec> Glasses = new List<CosmeticSpec>
        {
            new CosmeticSpec { Id = "none", DisplayName = "No Glasses", Rarity = "Starter", Price = 0, PrimaryColor = Color.gray, AccentColor = Color.white },
            new CosmeticSpec { Id = "shades_dark", DisplayName = "Cool Shades", Rarity = "Common", Price = 600, PrimaryColor = new Color(0.06f, 0.06f, 0.08f), AccentColor = new Color(0.82f, 0.86f, 0.92f) },
            new CosmeticSpec { Id = "aviators", DisplayName = "Gold Aviators", Rarity = "Common", Price = 950, PrimaryColor = new Color(0.92f, 0.72f, 0.22f), AccentColor = new Color(0.32f, 0.18f, 0.08f) },
            new CosmeticSpec { Id = "matrix_shades", DisplayName = "Matrix Rimless", Rarity = "Rare", Price = 1350, PrimaryColor = new Color(0.10f, 0.24f, 0.12f), AccentColor = new Color(0.18f, 1.0f, 0.36f), Emissive = true },
            new CosmeticSpec { Id = "cyber_visor", DisplayName = "Neon Cyber Visor", Rarity = "Epic", Price = 1800, PrimaryColor = new Color(0.12f, 0.16f, 0.22f), AccentColor = new Color(0.16f, 0.92f, 1.0f), Emissive = true },
            new CosmeticSpec { Id = "gold_monocle", DisplayName = "Golden Monocle", Rarity = "Epic", Price = 2000, PrimaryColor = new Color(0.98f, 0.78f, 0.20f), AccentColor = new Color(0.65f, 0.90f, 1.0f), Emissive = false }
        };

        public static int Coins { get; private set; }
        public static string EquippedSkinId { get; private set; } = "default";
        public static string EquippedCharSkinId { get; private set; } = "default";
        public static string EquippedHatId { get; private set; } = "none";
        public static string EquippedGlassesId { get; private set; } = "none";
        private static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            Coins = Mathf.Max(0, PlayerPrefs.GetInt(KeyCoins, 0));

            EquippedSkinId = PlayerPrefs.GetString(KeyEquippedSkin, "default");
            if (!IsSkinUnlocked(EquippedSkinId)) EquippedSkinId = "default";

            EquippedCharSkinId = PlayerPrefs.GetString(KeyEquippedCharSkin, "default");
            if (!IsCharSkinUnlocked(EquippedCharSkinId)) EquippedCharSkinId = "default";

            EquippedHatId = PlayerPrefs.GetString(KeyEquippedHat, "none");
            if (!IsHatUnlocked(EquippedHatId)) EquippedHatId = "none";

            EquippedGlassesId = PlayerPrefs.GetString(KeyEquippedGlasses, "none");
            if (!IsGlassesUnlocked(EquippedGlassesId)) EquippedGlassesId = "none";
        }

        public static bool IsSkinUnlocked(string skinId)
        {
            EnsureLoaded();
            if (skinId == "default") return true;
            return PlayerPrefs.GetInt(KeyUnlockedPrefix + skinId, 0) == 1;
        }

        public static bool IsCharSkinUnlocked(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id) || id == "default") return true;
            return PlayerPrefs.GetInt(KeyCharOwnedPrefix + id, 0) == 1;
        }

        public static bool IsHatUnlocked(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id) || id == "none") return true;
            return PlayerPrefs.GetInt(KeyHatOwnedPrefix + id, 0) == 1;
        }

        public static bool IsGlassesUnlocked(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id) || id == "none") return true;
            return PlayerPrefs.GetInt(KeyGlassesOwnedPrefix + id, 0) == 1;
        }

        public static WeaponSkinSpec GetEquippedSkin()
        {
            EnsureLoaded();
            WeaponSkinSpec found = Skins.Find(s => s.Id == EquippedSkinId);
            return found ?? Skins[0];
        }

        public static CharacterSkinSpec GetEquippedCharacterSkin()
        {
            EnsureLoaded();
            return CharacterSkins.Find(s => s.Id == EquippedCharSkinId) ?? CharacterSkins[0];
        }

        public static CosmeticSpec GetEquippedHat()
        {
            EnsureLoaded();
            return Hats.Find(h => h.Id == EquippedHatId) ?? Hats[0];
        }

        public static CosmeticSpec GetEquippedGlasses()
        {
            EnsureLoaded();
            return Glasses.Find(g => g.Id == EquippedGlassesId) ?? Glasses[0];
        }

        public static byte GetEquippedCharSkinIndex()
        {
            EnsureLoaded();
            int idx = CharacterSkins.FindIndex(s => s.Id == EquippedCharSkinId);
            return (byte)Mathf.Max(0, idx);
        }

        public static byte GetEquippedHatIndex()
        {
            EnsureLoaded();
            int idx = Hats.FindIndex(h => h.Id == EquippedHatId);
            return (byte)Mathf.Max(0, idx);
        }

        public static byte GetEquippedGlassesIndex()
        {
            EnsureLoaded();
            int idx = Glasses.FindIndex(g => g.Id == EquippedGlassesId);
            return (byte)Mathf.Max(0, idx);
        }

        public static CharacterSkinSpec GetCharacterSkinByIndex(byte idx)
            => CharacterSkins[Mathf.Clamp(idx, 0, CharacterSkins.Count - 1)];

        public static CosmeticSpec GetHatByIndex(byte idx)
            => Hats[Mathf.Clamp(idx, 0, Hats.Count - 1)];

        public static CosmeticSpec GetGlassesByIndex(byte idx)
            => Glasses[Mathf.Clamp(idx, 0, Glasses.Count - 1)];

        public static void AddCoins(int amount)
        {
            EnsureLoaded();
            if (amount <= 0) return;
            Coins += amount;
            PlayerPrefs.SetInt(KeyCoins, Coins);
            PlayerPrefs.Save();
        }

        public static bool TryBuyOrEquipSkin(string skinId, out string message)
        {
            EnsureLoaded();
            WeaponSkinSpec spec = Skins.Find(s => s.Id == skinId);
            if (spec == null) { message = "Skin not found."; return false; }
            return TryBuyOrEquipCore(
                skinId, spec.DisplayName, spec.Price,
                IsSkinUnlocked(skinId), KeyUnlockedPrefix, KeyEquippedSkin,
                id => EquippedSkinId = id, out message);
        }

        public static bool TryBuyOrEquipCharacterSkin(string charSkinId, out string message)
        {
            EnsureLoaded();
            CharacterSkinSpec spec = CharacterSkins.Find(s => s.Id == charSkinId);
            if (spec == null) { message = "Character skin not found."; return false; }
            return TryBuyOrEquipCore(
                charSkinId, spec.DisplayName, spec.Price,
                IsCharSkinUnlocked(charSkinId), KeyCharOwnedPrefix, KeyEquippedCharSkin,
                id => EquippedCharSkinId = id, out message);
        }

        public static bool TryBuyOrEquipHat(string hatId, out string message)
        {
            EnsureLoaded();
            CosmeticSpec spec = Hats.Find(h => h.Id == hatId);
            if (spec == null) { message = "Hat not found."; return false; }
            return TryBuyOrEquipCore(
                hatId, spec.DisplayName, spec.Price,
                IsHatUnlocked(hatId), KeyHatOwnedPrefix, KeyEquippedHat,
                id => EquippedHatId = id, out message);
        }

        public static bool TryBuyOrEquipGlasses(string glassesId, out string message)
        {
            EnsureLoaded();
            CosmeticSpec spec = Glasses.Find(g => g.Id == glassesId);
            if (spec == null) { message = "Glasses not found."; return false; }
            return TryBuyOrEquipCore(
                glassesId, spec.DisplayName, spec.Price,
                IsGlassesUnlocked(glassesId), KeyGlassesOwnedPrefix, KeyEquippedGlasses,
                id => EquippedGlassesId = id, out message);
        }

        private static bool TryBuyOrEquipCore(
            string itemId,
            string displayName,
            int price,
            bool isOwned,
            string ownedPrefix,
            string equippedKey,
            Action<string> setEquipped,
            out string message)
        {
            if (isOwned)
            {
                setEquipped(itemId);
                PlayerPrefs.SetString(equippedKey, itemId);
                PlayerPrefs.Save();
                message = $"Equipped {displayName}!";
                return true;
            }

            if (Coins < price)
            {
                message = $"Need {price - Coins} $ more for {displayName}!";
                return false;
            }

            Coins -= price;
            PlayerPrefs.SetInt(KeyCoins, Coins);
            PlayerPrefs.SetInt(ownedPrefix + itemId, 1);
            setEquipped(itemId);
            PlayerPrefs.SetString(equippedKey, itemId);
            PlayerPrefs.Save();
            message = $"Purchased & equipped {displayName}!";
            return true;
        }

        public static bool TryRedeemPromoCode(string rawCode, out string message)
        {
            EnsureLoaded();
            string code = string.IsNullOrWhiteSpace(rawCode) ? "" : rawCode.Trim().ToUpperInvariant();
            if (code == PromoCode1000)
            {
                if (PlayerPrefs.GetInt(KeyPromoPrefix + PromoCode1000, 0) == 1)
                {
                    AddCoins(PromoRewardCoins);
                    message = $"+{PromoRewardCoins} $ added! Balance: {Coins} $";
                    return true;
                    //message = "Promo code SHOGUN1000 was already redeemed.";
                    //return false;
                }
                PlayerPrefs.SetInt(KeyPromoPrefix + PromoCode1000, 1);
                AddCoins(PromoRewardCoins);
                message = $"+{PromoRewardCoins} $ added! Balance: {Coins} $";
                return true;
            }

            message = "Invalid promo code.";
            return false;
        }

        public static void ApplyEquippedSkinToModel(GameObject gunRoot, WeaponId weaponId)
        {
            WeaponSkinSpec skin = GetEquippedSkin();
            if (skin == null || skin.Id == "default" || gunRoot == null) return;

            Material primaryMat = skin.Id == "jade_bamboo"
                ? MaterialLibrary.GetPbrSet($"SkinPrim_{skin.Id}", "bamboo_wall", new Vector2(2f, 2f), new Color(0.45f, 1.0f, 0.62f), skin.Metallic * 0.45f, skin.Smoothness, 0.9f)
                : MaterialLibrary.GetPaintedMetalPbr($"SkinPrim_{skin.Id}", skin.PrimaryTint, skin.Metallic, skin.Smoothness);

            Material secondaryMat = MaterialLibrary.GetPbrNormalTint(
                $"SkinSec_{skin.Id}",
                skin.SecondaryTint,
                "fabric_leather_02",
                new Vector2(3f, 3f),
                skin.Metallic * 0.55f,
                skin.Smoothness * 0.85f,
                0.95f);

            Material accentMat = MaterialLibrary.GetPaintedMetalPbr(
                $"SkinAcc_{skin.Id}",
                skin.AccentEmission == Color.clear ? skin.PrimaryTint : skin.AccentEmission,
                0.55f,
                0.82f,
                skin.AccentEmission == Color.clear ? (Color?)null : skin.AccentEmission * 0.85f);

            foreach (Renderer r in gunRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                // Keep glowing sights / scope lens untouched so aiming remains crisp
                if (n.Contains("Dot") || n.Contains("Glow") || n.Contains("Fiber") || n.Contains("Lens") || n.Contains("HoloTick"))
                    continue;

                if (n.Contains("Accent") || n.Contains("Strip") || n.Contains("Drum") || n.Contains("AmmoBox") || n.Contains("Tsuba"))
                    r.sharedMaterial = accentMat;
                else if (n.Contains("Grip") || n.Contains("Stock") || n.Contains("Frame") || n.Contains("Mag") || n.Contains("Scope"))
                    r.sharedMaterial = secondaryMat;
                else
                    r.sharedMaterial = primaryMat;
            }
        }
    }
}
