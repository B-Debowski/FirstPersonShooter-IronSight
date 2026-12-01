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

    /// <summary>
    /// Manages player coins ($), match win rewards (+50$), promo code redemption (SHOGUN1000 -> +1000$),
    /// and purchasable weapon skins (20 to 100 wins worth of grinding).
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

        public static int Coins { get; private set; }
        public static string EquippedSkinId { get; private set; } = "default";
        private static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            Coins = Mathf.Max(0, PlayerPrefs.GetInt(KeyCoins, 0));
            EquippedSkinId = PlayerPrefs.GetString(KeyEquippedSkin, "default");
            if (!IsSkinUnlocked(EquippedSkinId))
                EquippedSkinId = "default";
        }

        public static bool IsSkinUnlocked(string skinId)
        {
            EnsureLoaded();
            if (skinId == "default") return true;
            return PlayerPrefs.GetInt(KeyUnlockedPrefix + skinId, 0) == 1;
        }

        public static WeaponSkinSpec GetEquippedSkin()
        {
            EnsureLoaded();
            WeaponSkinSpec found = Skins.Find(s => s.Id == EquippedSkinId);
            return found ?? Skins[0];
        }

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
            if (spec == null)
            {
                message = "Skin not found.";
                return false;
            }

            if (IsSkinUnlocked(skinId))
            {
                EquippedSkinId = skinId;
                PlayerPrefs.SetString(KeyEquippedSkin, EquippedSkinId);
                PlayerPrefs.Save();
                message = $"Equipped {spec.DisplayName}!";
                return true;
            }

            if (Coins < spec.Price)
            {
                message = $"Need {spec.Price - Coins} $ more for {spec.DisplayName}!";
                return false;
            }

            Coins -= spec.Price;
            PlayerPrefs.SetInt(KeyCoins, Coins);
            PlayerPrefs.SetInt(KeyUnlockedPrefix + skinId, 1);
            EquippedSkinId = skinId;
            PlayerPrefs.SetString(KeyEquippedSkin, EquippedSkinId);
            PlayerPrefs.Save();
            message = $"Purchased & equipped {spec.DisplayName}!";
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
                    message = "Promo code SHOGUN1000 was already redeemed.";
                    return false;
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

            Material primaryMat = MaterialLibrary.GetSolid(
                $"SkinPrim_{skin.Id}", skin.PrimaryTint, skin.Metallic, skin.Smoothness);
            Material secondaryMat = MaterialLibrary.GetSolid(
                $"SkinSec_{skin.Id}", skin.SecondaryTint, skin.Metallic * 0.7f, skin.Smoothness * 0.85f);
            Material accentMat = MaterialLibrary.GetSolid(
                $"SkinAcc_{skin.Id}",
                skin.AccentEmission == Color.clear ? skin.PrimaryTint : skin.AccentEmission,
                0.5f, 0.8f,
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
