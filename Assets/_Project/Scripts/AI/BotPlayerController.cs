using System.Collections.Generic;
using DeathNoteBR.Combat;
using DeathNoteBR.Core;
using DeathNoteBR.NoteUser;
using DeathNoteBR.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeathNoteBR.AI
{
    /// <summary>
    /// Server-authoritative AI bot controller for solo/mixed matches.
    /// Human bots patrol and hunt Note Users caught writing; Note User bots blend in,
    /// read unoccluded Nameplates, and write Aliases in the Notebook.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerNetworkState))]
    public class BotPlayerController : NetworkBehaviour
    {
        [Header("Navigation")]
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField] private float arenaRadius = 22f;
        [SerializeField] private float gravity = -20f;
        [SerializeField] private LayerMask lineOfSightMask = ~0;

        [Header("Combat & Notebook")]
        [SerializeField] private float humanDetectRange = 28f;
        [SerializeField] private float botAimSpread = 0.06f;
        [SerializeField] private float notebookWriteDuration = 2.0f;
        [SerializeField] private float notebookKillCooldown = 6.0f;

        private CharacterController _controller;
        private PlayerNetworkState _state;
        private BasicFirearm _firearm;
        private KillValidator _killValidator;

        private Vector3 _roamTarget;
        private float _roamTimer;
        private float _verticalVelocity;

        private float _decisionTimer;
        private PlayerNetworkState _combatTarget;
        private PlayerNetworkState _pendingVictim;
        private float _writingTimer;
        private float _killCooldownTimer;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _state = GetComponent<PlayerNetworkState>();
            _firearm = GetComponent<BasicFirearm>();
            _killValidator = GetComponent<KillValidator>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _state.OnDamagedServer += HandleDamagedServer;
                PickNewRoamPoint();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                _state.OnDamagedServer -= HandleDamagedServer;
            }
        }

        private void HandleDamagedServer(ulong attackerClientId)
        {
            if (!_state.IsBot.Value || !_state.IsAlive.Value) return;
            if (_state.ServerRole != PlayerRole.Human) return;

            IReadOnlyList<PlayerNetworkState> players = MatchManager.Instance?.GetRegisteredPlayers();
            if (players == null) return;

            foreach (PlayerNetworkState p in players)
            {
                if (p != null && !p.IsBot.Value && p.OwnerClientId == attackerClientId && p.IsAlive.Value)
                {
                    _combatTarget = p;
                    break;
                }
            }
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || !_state.IsBot.Value) return;

            if (!_state.IsAlive.Value)
            {
                ApplyGravityOnly();
                return;
            }

            if (MatchManager.Instance == null || MatchManager.Instance.CurrentPhase.Value != MatchPhase.Playing)
            {
                ApplyGravityOnly();
                return;
            }

            BotBehaviorMode botMode = MatchManager.Instance.BotMode.Value;
            if (botMode == BotBehaviorMode.StandStill)
            {
                ApplyGravityOnly();
                return;
            }
            if (botMode == BotBehaviorMode.PatrolOnly)
            {
                RoamArena();
                return;
            }

            if (_killCooldownTimer > 0f) _killCooldownTimer -= Time.deltaTime;

            if (_state.ServerRole == PlayerRole.NoteUser)
            {
                UpdateNoteUserBot();
            }
            else if (_state.ServerRole == PlayerRole.Human)
            {
                UpdateHumanBot();
            }
        }

        private void UpdateHumanBot()
        {
            _decisionTimer -= Time.deltaTime;
            if (_decisionTimer <= 0f)
            {
                _decisionTimer = 0.25f;
                _combatTarget = FindSuspiciousTargetServer();
            }

            if (_combatTarget != null && _combatTarget.IsAlive.Value && HasLineOfSight(_combatTarget, humanDetectRange))
            {
                Vector3 toTarget = _combatTarget.EyePoint.position - _state.EyePoint.position;
                Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flatDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDir), Time.deltaTime * 10f);
                }

                Vector3 spread = new(
                    Random.Range(-botAimSpread, botAimSpread),
                    Random.Range(-botAimSpread, botAimSpread),
                    Random.Range(-botAimSpread, botAimSpread));
                _firearm?.TryFireServer(_state.EyePoint.position, toTarget.normalized + spread);

                // Strafe slightly while firing
                MoveToward(transform.position + transform.right * Mathf.Sin(Time.time * 2f) * 2f, moveSpeed * 0.6f);
            }
            else
            {
                _combatTarget = null;
                RoamArena();
            }
        }

        private void UpdateNoteUserBot()
        {
            if (_state.IsWritingInNotebook.Value)
            {
                ApplyGravityOnly();
                _writingTimer -= Time.deltaTime;
                if (_writingTimer <= 0f)
                {
                    if (_pendingVictim != null && _pendingVictim.IsAlive.Value)
                    {
                        _killValidator?.SubmitNotebookNameServer(_pendingVictim.ServerAlias);
                    }
                    _killValidator?.SetNotebookOpenServer(false);
                    _pendingVictim = null;
                    _killCooldownTimer = notebookKillCooldown;
                }
                return;
            }

            _decisionTimer -= Time.deltaTime;
            if (_decisionTimer <= 0f && _killCooldownTimer <= 0f)
            {
                _decisionTimer = 0.35f;
                float range = MatchManager.Instance.Config != null ? MatchManager.Instance.Config.nameplateBaseRange : 18f;
                PlayerNetworkState victim = FindVisibleHumanVictimServer(range);
                if (victim != null)
                {
                    _pendingVictim = victim;
                    _writingTimer = notebookWriteDuration;
                    _killValidator?.SetNotebookOpenServer(true);
                    return;
                }
            }

            RoamArena();
        }

        private PlayerNetworkState FindSuspiciousTargetServer()
        {
            IReadOnlyList<PlayerNetworkState> players = MatchManager.Instance.GetRegisteredPlayers();
            foreach (PlayerNetworkState p in players)
            {
                if (p == null || p == _state || !p.IsAlive.Value) continue;
                if (p.IsWritingInNotebook.Value && HasLineOfSight(p, humanDetectRange))
                {
                    return p;
                }
            }
            return _combatTarget != null && _combatTarget.IsAlive.Value ? _combatTarget : null;
        }

        private PlayerNetworkState FindVisibleHumanVictimServer(float range)
        {
            IReadOnlyList<PlayerNetworkState> players = MatchManager.Instance.GetRegisteredPlayers();
            foreach (PlayerNetworkState p in players)
            {
                if (p == null || p == _state || !p.IsAlive.Value) continue;
                if (p.ServerRole != PlayerRole.Human) continue;
                if (p.IsHiddenInCover.Value && p.IsCrouching.Value) continue;

                if (HasLineOfSight(p, range))
                {
                    return p;
                }
            }
            return null;
        }

        private bool HasLineOfSight(PlayerNetworkState target, float range)
        {
            Vector3 eye = _state.EyePoint.position;
            Vector3 targetPos = target.NameplateAnchor.position;
            if ((targetPos - eye).sqrMagnitude > range * range) return false;

            if (Physics.Linecast(eye, targetPos, out RaycastHit hit, lineOfSightMask, QueryTriggerInteraction.Ignore))
            {
                return hit.transform.IsChildOf(target.transform);
            }
            return true;
        }

        private void RoamArena()
        {
            _roamTimer -= Time.deltaTime;
            Vector3 flatDelta = _roamTarget - transform.position;
            flatDelta.y = 0f;

            if (_roamTimer <= 0f || flatDelta.sqrMagnitude < 2.25f)
            {
                PickNewRoamPoint();
            }
            else if (Physics.SphereCast(transform.position + Vector3.up * 0.6f, 0.38f, transform.forward, out _, 1.5f, lineOfSightMask, QueryTriggerInteraction.Ignore))
            {
                PickNewRoamPoint();
            }

            MoveToward(_roamTarget, moveSpeed);
        }

        private void PickNewRoamPoint()
        {
            Vector2 rnd = Random.insideUnitCircle * arenaRadius;
            _roamTarget = new Vector3(rnd.x, transform.position.y, rnd.y);
            _roamTimer = Random.Range(3f, 7f);
        }

        private void MoveToward(Vector3 target, float speed)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                dir.Normalize();
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
            }

            UpdateVerticalVelocity();
            Vector3 velocity = dir * speed + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }

        private void ApplyGravityOnly()
        {
            UpdateVerticalVelocity();
            _controller.Move(Vector3.up * _verticalVelocity * Time.deltaTime);
        }

        private void UpdateVerticalVelocity()
        {
            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            _verticalVelocity += gravity * Time.deltaTime;
        }
    }
}
