using System.Collections.Generic;
using IronSight.Core;
using IronSight.Map;
using IronSight.Networking;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Player
{
    /// <summary>
    /// Balanced AI bot for Solo and optional Host fill.
    /// Moves smoothly along arena waypoints without erratic spinning, respects weapon range,
    /// fires realistic bursts with reaction time, and avoids excessive headshot spam.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class BotController : MonoBehaviour
    {
        private readonly struct BotTuning
        {
            public readonly float ReactionDelay;
            public readonly float SpreadNormal;
            public readonly float SpreadShotgun;
            public readonly float FireIntervalMul;
            public readonly float BurstPauseMul;
            public readonly float DetectionRange;
            public readonly float SpeedMul;
            public readonly float AimHeightStand;

            public BotTuning(float react, float spread, float shotSpread, float fireMul, float pauseMul, float range, float spdMul, float aimY)
            {
                ReactionDelay = react;
                SpreadNormal = spread;
                SpreadShotgun = shotSpread;
                FireIntervalMul = fireMul;
                BurstPauseMul = pauseMul;
                DetectionRange = range;
                SpeedMul = spdMul;
                AimHeightStand = aimY;
            }
        }

        // 0 = Easy, 1 = Normal, 2 = Hard, 3 = Insane
        private static readonly BotTuning[] TuningTable =
        {
            new BotTuning(0.78f, 0.145f, 0.085f, 1.38f, 1.48f, 30f, 0.86f, 0.96f),
            new BotTuning(0.42f, 0.088f, 0.060f, 1.00f, 1.00f, 42f, 1.00f, 1.10f),
            new BotTuning(0.24f, 0.048f, 0.042f, 0.82f, 0.70f, 56f, 1.10f, 1.24f),
            new BotTuning(0.14f, 0.024f, 0.028f, 0.68f, 0.45f, 70f, 1.18f, 1.38f)
        };

        private static BotTuning CurrentTuning =>
            TuningTable[Mathf.Clamp(GameSettings.BotDifficultyIndex, 0, TuningTable.Length - 1)];

        private CharacterController _cc;
        private PlayerAvatar _avatar;
        private Vector3 _moveTarget;
        private float _repathTime;
        private float _nextFireTime;
        private float _burstPauseUntil;
        private int _burstShotsLeft;
        private float _strafeSign = 1f;
        private float _strafeFlipTime;
        private float _verticalVel;
        private int _magRemaining = 12;
        private float _reloadUntil;
        private byte _lastTargetId;
        private float _targetAcquiredAt;

        public void Initialize(PlayerAvatar avatar)
        {
            _avatar = avatar;
            _cc = GetComponent<CharacterController>();
            _cc.radius = 0.36f;
            _cc.height = 1.80f;
            _cc.center = new Vector3(0f, 0.90f, 0f);
            _cc.stepOffset = 0.45f;
            PickNewWaypoint();
        }

        public void TeleportTo(Vector3 pos, float yaw)
        {
            if (_cc != null) _cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _verticalVel = 0f;
            _lastTargetId = 0;
            _burstShotsLeft = 0;
            _magRemaining = WeaponDatabase.Get(_avatar != null ? _avatar.CurrentWeapon : WeaponId.Pistol).MagazineSize;
            if (_cc != null) _cc.enabled = true;
            _avatar?.SetPoseImmediate(pos, yaw, 0f, false);
            PickNewWaypoint();
        }

        private void Update()
        {
            if (_avatar == null || _avatar.IsDead || GameManager.Instance == null || GameManager.Instance.IsMatchOver)
                return;

            PlayerAvatar target = FindVisibleTarget(out Vector3 aimPoint, out float distToTarget);

            if (target != null)
            {
                if (target.PlayerId != _lastTargetId)
                {
                    _lastTargetId = target.PlayerId;
                    _targetAcquiredAt = Time.time;
                    _burstShotsLeft = 0;
                }
                HandleCombat(target, aimPoint, distToTarget);
            }
            else
            {
                _lastTargetId = 0;
                HandleRoam();
            }

            _avatar.SetPoseImmediate(transform.position, transform.eulerAngles.y, 0f, false);
        }

        private void HandleRoam()
        {
            if (Time.time >= _repathTime || Vector3.Distance(transform.position, _moveTarget) < 2.2f)
            {
                PickNewWaypoint();
            }

            MoveToward(_moveTarget, 4.7f * CurrentTuning.SpeedMul);
        }

        private void HandleCombat(PlayerAvatar target, Vector3 aimPoint, float dist)
        {
            BotTuning tune = CurrentTuning;
            Vector3 toTarget = aimPoint - transform.position;
            Vector3 flatTo = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flatTo.sqrMagnitude > 0.04f)
            {
                Quaternion desired = Quaternion.LookRotation(flatTo);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, 5.2f * tune.SpeedMul * Time.deltaTime);
            }

            if (Time.time >= _strafeFlipTime)
            {
                _strafeSign = Random.value > 0.5f ? 1f : -1f;
                _strafeFlipTime = Time.time + Random.Range(2.0f, 3.6f);
            }

            WeaponSpec spec = WeaponDatabase.Get(_avatar.CurrentWeapon);
            float idealDist = spec.IsMelee ? 1.8f : Mathf.Clamp(spec.MaxRange * 0.45f, 7f, 22f);

            // Calm, steady tactical positioning instead of erratic spinning
            Vector3 moveDir = transform.right * (_strafeSign * (spec.IsMelee ? 0.25f : 0.65f));
            if (dist > idealDist + (spec.IsMelee ? 0.4f : 4f)) moveDir += transform.forward * (spec.IsMelee ? 1.15f : 0.75f);
            else if (!spec.IsMelee && dist < idealDist - 4f && dist > 3f) moveDir -= transform.forward * 0.45f;

            float baseCombatSpeed = (spec.IsMelee ? 4.8f : 3.4f) * spec.MoveSpeedMultiplier * tune.SpeedMul;
            ApplyCcMove(moveDir.normalized * baseCombatSpeed);

            // Don't shoot if reloading, still reacting, or target is outside effective weapon range
            if (Time.time < _reloadUntil) return;
            if (Time.time - _targetAcquiredAt < tune.ReactionDelay) return;
            if (dist > spec.MaxRange * (spec.IsMelee ? 0.95f : 0.75f)) return;

            if (_magRemaining <= 0)
            {
                _reloadUntil = Time.time + spec.ReloadDuration;
                _magRemaining = spec.MagazineSize;
                return;
            }

            if (Time.time < _burstPauseUntil) return;

            if (_burstShotsLeft <= 0)
            {
                _burstShotsLeft = spec.IsAutomatic ? Random.Range(2, 5) : 1;
            }

            if (Time.time >= _nextFireTime)
            {
                float intervalScale = (spec.IsAutomatic ? Random.Range(1.7f, 2.5f) : Random.Range(1.5f, 2.3f)) * tune.FireIntervalMul;
                _nextFireTime = Time.time + Mathf.Max(0.11f, spec.FireInterval * intervalScale);
                _magRemaining--;
                _burstShotsLeft--;

                if (_burstShotsLeft <= 0)
                {
                    _burstPauseUntil = Time.time + (spec.IsAutomatic ? Random.Range(0.65f, 1.35f) : Random.Range(0.75f, 1.45f)) * tune.BurstPauseMul;
                }

                Vector3 eye = transform.position + Vector3.up * 1.54f;
                Vector3 dir = (aimPoint - eye).normalized;
                float botSpread = spec.PelletsPerShot > 1 ? tune.SpreadShotgun : tune.SpreadNormal;
                dir = FirstPersonController.ApplySpread(dir, botSpread);
                GameManager.Instance.ServerProcessShot(_avatar.PlayerId, _avatar.CurrentWeapon, eye, dir, false, 0.0);
            }
        }

        private void PickNewWaypoint()
        {
            _repathTime = Time.time + Random.Range(6.0f, 10.5f);

            bool isGunGame = GameManager.Instance != null && GameManager.Instance.Mode == MatchMode.GunGame;
            bool isLaptop = GameManager.Instance != null && GameManager.Instance.Mode == MatchMode.LaptopCapture;

            if (isLaptop && LaptopObjective.Instance != null && Random.value < 0.72f)
            {
                _moveTarget = LaptopObjective.Instance.transform.position + new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f));
                return;
            }

            if (!isGunGame && _avatar.CurrentWeapon == WeaponId.Pistol && WeaponSpawner.AllSpawners.Count > 0 && Random.value < 0.65f)
            {
                var avail = new List<WeaponSpawner>();
                foreach (WeaponSpawner ws in WeaponSpawner.AllSpawners)
                {
                    if (ws.IsAvailable && ws.Weapon != WeaponId.Pistol) avail.Add(ws);
                }
                if (avail.Count > 0)
                {
                    _moveTarget = avail[Random.Range(0, avail.Count)].transform.position;
                    return;
                }
            }

            if (ArenaMapBuilder.WaypointList.Count > 0)
            {
                Vector3 next = ArenaMapBuilder.WaypointList[Random.Range(0, ArenaMapBuilder.WaypointList.Count)];
                // Pick a waypoint meaningfully far away so bot doesn't spin in place
                if (Vector3.Distance(next, transform.position) < 6f && ArenaMapBuilder.WaypointList.Count > 1)
                    next = ArenaMapBuilder.WaypointList[Random.Range(0, ArenaMapBuilder.WaypointList.Count)];
                _moveTarget = next;
            }
            else
            {
                _moveTarget = new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
            }
        }

        private void MoveToward(Vector3 worldTarget, float speed)
        {
            Vector3 delta = worldTarget - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0.25f)
            {
                Quaternion look = Quaternion.LookRotation(delta);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 4.2f * Time.deltaTime);
                ApplyCcMove(delta.normalized * speed);
            }
            else
            {
                ApplyCcMove(Vector3.zero);
            }
        }

        private void ApplyCcMove(Vector3 horizVel)
        {
            if (_cc.isGrounded)
            {
                _verticalVel = -2f;
                if (horizVel.sqrMagnitude > 0.5f && Physics.Raycast(transform.position + Vector3.up * 0.45f, horizVel.normalized, 1.0f))
                    _verticalVel = 7.0f;
            }
            else
            {
                _verticalVel += -21f * Time.deltaTime;
            }

            Vector3 motion = new Vector3(horizVel.x, _verticalVel, horizVel.z) * Time.deltaTime;
            _cc.Move(motion);
        }

        private PlayerAvatar FindVisibleTarget(out Vector3 aimPoint, out float bestDist)
        {
            BotTuning tune = CurrentTuning;
            aimPoint = Vector3.zero;
            bestDist = tune.DetectionRange;
            PlayerAvatar best = null;
            Vector3 eye = transform.position + Vector3.up * 1.54f;

            bool teamMode = GameManager.Instance != null && GameManager.Instance.IsTeamMode;

            foreach (PlayerAvatar cand in GameManager.Instance.AllAvatars)
            {
                if (cand == null || cand == _avatar || cand.IsDead) continue;
                if (teamMode && cand.Team != 0 && cand.Team == _avatar.Team) continue;

                Vector3 targetPt = cand.IsProne
                    ? cand.transform.position + Vector3.up * 0.35f
                    : cand.transform.position + Vector3.up * (cand.IsCrouching ? tune.AimHeightStand * 0.72f : tune.AimHeightStand);
                Vector3 to = targetPt - eye;
                float dist = to.magnitude;
                if (dist > bestDist || dist < 0.2f) continue;

                RaycastHit[] losHits = Physics.RaycastAll(eye, to / dist, dist, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(losHits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit hit in losHits)
                {
                    Hitbox hb = hit.collider.GetComponent<Hitbox>();
                    if (hb != null)
                    {
                        if (hb.OwnerPlayerId == _avatar.PlayerId) continue;
                        if (hb.OwnerPlayerId == cand.PlayerId)
                        {
                            bestDist = dist;
                            best = cand;
                            aimPoint = targetPt;
                        }
                        break;
                    }
                    if (hit.collider is CharacterController || hit.collider.GetComponentInParent<PlayerAvatar>() != null)
                        continue;
                    break;
                }
            }

            return best;
        }
    }
}
