using UnityEngine;

namespace IronSight.Player
{
    /// <summary>
    /// Attached to every damageable collider on a player or bot.
    /// Head hitboxes strictly have IsHeadshot = true and DamageMultiplier = 2.0f.
    /// </summary>
    public sealed class Hitbox : MonoBehaviour
    {
        public byte OwnerPlayerId;
        public bool IsHeadshot;
        public float DamageMultiplier = 1.0f;

        public void Configure(byte ownerId, bool isHeadshot)
        {
            OwnerPlayerId = ownerId;
            IsHeadshot = isHeadshot;
            DamageMultiplier = isHeadshot ? 2.0f : 1.0f;
        }
    }
}
