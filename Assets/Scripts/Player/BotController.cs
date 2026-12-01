using System.Collections.Generic;
using IronSight.Core;
using IronSight.Map;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Player
{
    /// <summary>
    /// AI opponent bot for Solo Practice and optional Host fill.
    /// Patrols arena waypoints and weapon spawners, picks up weapons, strafes in combat,
    /// and fires through the exact same ServerProcessShot & Hitbox (2x Headshot) pipeline.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class BotController : MonoBehaviour
    {
        private CharacterController _cc;
        private PlayerAvatar _avatar;
        private Vector3 _moveTarget;
        private float _repathTime;
        private float _nextFireTime;
        private float _strafeSign = 1f;
        private float _strafeFlipTime;
        private float _verticalVel;
        private int _magRemaining = 12;
        private float _reloadUntil;

        public void Initialize(PlayerAvatar avatar)
        {
            _avatar = avatar;
            _cc = GetComponent<CharacterController>();
            _cc.radius = 0.36f;
            _cc.height = 1.80f;
            _cc.center = new Vector3(0f, 0.90f, 0f);
            _cc.stepOffset = 0.42f;
            PickNewWaypoint();
        }

        public void TeleportTo(Vector3 pos, float yaw)
        {
            if (_cc != null) _cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _verticalVel = 0f;
            if (_cc != null) _cc.enabled = true;
            _avatar?.SetPoseImmediate(pos, yaw, 0f, false);
            PickNewWaypoint();
        }

        private void Update()
        {
            if (_avatar == null || _avatar.IsDead || GameManager.Instance == null || GameManager.Instance.IsMatchOver)
                return;

            PlayerAvatar target = FindVisibleTarget(out Vector3 aimPoint);

            if (target != null)
            {
                HandleCombat(target, aimPoint);
            }
            else
            {
                HandleRoam();
            }

            _avatar.SetPoseImmediate(transform.position, transform.eulerAngles.y, 0f, false);
        }

        private void HandleRoam()
        {
            if (Time.time >= _repathTime || Vector3.Distance(transform.position, _moveTarget) < 1.6f)
            {
                PickNewWaypoint();
            }

            MoveToward(_moveTarget, 5.2f);
        }

        private void HandleCombat(PlayerAvatar target, Vector3 aimPoint)
        {
            Vector3 toTarget = aimPoint - transform.position;
            Vector3 flatTo = new Vector3(toTarget.x, 0f, toTarget.z);
            if (flatTo.sqrMagnitude > 0.01f)
            {
                Quaternion desired = Quaternion.LookRotation(flatTo);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, 9f * Time.deltaTime);
            }

            if (Time.time >= _strafeFlipTime)
            {
                _strafeSign = Random.value > 0.5f ? 1f : -1f;
                _strafeFlipTime = Time.time + Random.Range(0.7f, 1.6f);
            }

            float dist = flatTo.magnitude;
            Vector3 moveDir = transform.right * _strafeSign;
            if (dist > 15f) moveDir += transform.forward * 0.7f;
            else if (dist < 6f) moveDir -= transform.forward * 0.6f;

            ApplyCcMove(moveDir.normalized * 4.8f);

            // Firing logic
            if (Time.time < _reloadUntil) return;

            WeaponSpec spec = WeaponDatabase.Get(_avatar.CurrentWeapon);
            if (_magRemaining <= 0)
            {
                _reloadUntil = Time.time + spec.ReloadDuration;
                _magRemaining = spec.MagazineSize;
                return;
            }

            if (Time.time >= _nextFireTime)
            {
                _nextFireTime = Time.time + spec.FireInterval * Random.Range(1.35f, 2.2f);
                _magRemaining--;

                Vector3 eye = transform.position + Vector3.up * 1.56f;
                Vector3 dir = (aimPoint - eye).normalized;
                // Human-like bot accuracy spread
                dir = FirstPersonController.ApplySpread(dir, 0.042f);
                GameManager.Instance.ServerProcessShot(_avatar.PlayerId, _avatar.CurrentWeapon, eye, dir, false, 0.0);
            }
        }

        private void PickNewWaypoint()
        {
            _repathTime = Time.time + Random.Range(3.5f, 6.5f);
            // Bias toward available weapon spawners if holding only pistol
            if (_avatar.CurrentWeapon == WeaponId.Pistol && WeaponSpawner.AllSpawners.Count > 0 && Random.value < 0.75f)
            {
                List<WeaponSpawner> avail = new List<WeaponSpawner>();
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
                _moveTarget = ArenaMapBuilder.WaypointList[Random.Range(0, ArenaMapBuilder.WaypointList.Count)];
            }
            else
            {
                _moveTarget = new Vector3(Random.Range(-22f, 22f), 0f, Random.Range(-22f, 22f));
            }
        }

        private void MoveToward(Vector3 worldTarget, float speed)
        {
            Vector3 delta = worldTarget - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > 0.05f)
            {
                Quaternion look = Quaternion.LookRotation(delta);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 7f * Time.deltaTime);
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
                // Jump occasionally if stuck against a step/obstacle
                if (horizVel.sqrMagnitude > 0.5f && Physics.Raycast(transform.position + Vector3.up * 0.4f, horizVel.normalized, 0.9f))
                    _verticalVel = 7.0f;
            }
            else
            {
                _verticalVel += -21f * Time.deltaTime;
            }

            Vector3 motion = new Vector3(horizVel.x, _verticalVel, horizVel.z) * Time.deltaTime;
            _cc.Move(motion);
        }

        private PlayerAvatar FindVisibleTarget(out Vector3 aimPoint)
        {
            aimPoint = Vector3.zero;
            PlayerAvatar best = null;
            float bestDist = 48f;
            Vector3 eye = transform.position + Vector3.up * 1.56f;

            foreach (PlayerAvatar cand in GameManager.Instance.AllAvatars)
            {
                if (cand == null || cand == _avatar || cand.IsDead) continue;

                // Aim mostly at chest, occasionally head
                Vector3 targetPt = cand.transform.position + Vector3.up * (Random.value < 0.22f ? 1.62f : 1.15f);
                Vector3 to = targetPt - eye;
                float dist = to.magnitude;
                if (dist > bestDist) continue;

                if (Physics.Raycast(eye, to / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                {
                    Hitbox hb = hit.collider.GetComponent<Hitbox>();
                    if (hb != null && hb.OwnerPlayerId == cand.PlayerId)
                    {
                        bestDist = dist;
                        best = cand;
                        aimPoint = targetPt;
                    }
                }
            }

            return best;
        }
    }
}
