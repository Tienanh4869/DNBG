using System.Collections;
using System.Collections.Generic;
using DeathNoteBR.Core;
using DeathNoteBR.NoteUser;
using DeathNoteBR.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DeathNoteBR.UI
{
    /// <summary>
    /// Coordinates local player HUD: role/alias banner, health, match timer, alive counts,
    /// kill feed, crosshair, heartbeat warning, and role-specific action buttons.
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        [Header("HUD Texts")]
        [SerializeField] private TMP_Text roleText;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text matchBannerText;
        [SerializeField] private TMP_Text aliveCountsText;
        [SerializeField] private TMP_Text killFeedText;
        [SerializeField] private TMP_Text botModeButtonText;

        [Header("Role Action Roots")]
        [SerializeField] private GameObject humanControlsRoot;
        [SerializeField] private GameObject noteUserControlsRoot;
        [SerializeField] private GameObject mobileControlsRoot;
        [SerializeField] private GameObject crosshairRoot;
        [SerializeField] private GameObject heartbeatWarningRoot;
        [SerializeField] private GameObject lobbyButtonsRoot;
        [SerializeField] private NotebookUI notebookUI;

        private PlayerNetworkState _localPlayer;
        private float _heartbeatTimer;
        private float _deathScreenTimer;
        private DeathCauseInfo _lastDeathCause;
        private readonly Queue<string> _killFeedLines = new();
        private float _killFeedClearTimer;
        private bool _subscribedToMatchManager;

        private void Update()
        {
            TryBindLocalPlayer();
            TryBindMatchManager();
            UpdateMatchHUD();
            HandleDesktopShortcutsAndCursor();

            if (_heartbeatTimer > 0f)
            {
                _heartbeatTimer -= Time.deltaTime;
                if (_heartbeatTimer <= 0f && heartbeatWarningRoot != null)
                {
                    heartbeatWarningRoot.SetActive(false);
                }
            }

            if (_deathScreenTimer > 0f)
            {
                _deathScreenTimer -= Time.deltaTime;
            }

            if (_killFeedClearTimer > 0f)
            {
                _killFeedClearTimer -= Time.deltaTime;
                if (_killFeedClearTimer <= 0f && killFeedText != null)
                {
                    _killFeedLines.Clear();
                    killFeedText.text = string.Empty;
                }
            }
        }

        private void TryBindMatchManager()
        {
            if (_subscribedToMatchManager || MatchManager.Instance == null) return;
            MatchManager.Instance.OnKillFeedReceived += HandleKillFeedReceived;
            _subscribedToMatchManager = true;
        }

        private void TryBindLocalPlayer()
        {
            if (_localPlayer != null || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient)
                return;

            NetworkObject localObj = NetworkManager.Singleton.LocalClient?.PlayerObject;
            if (localObj == null) return;

            _localPlayer = localObj.GetComponent<PlayerNetworkState>();
            if (_localPlayer == null) return;

            _localPlayer.OnLocalRoleAssigned += HandleRoleAssigned;
            _localPlayer.Health.OnValueChanged += HandleHealthChanged;
            _localPlayer.OnHeartbeatWarning += HandleHeartbeatWarning;
            _localPlayer.OnDeathNoteEliminated += HandleDeathNoteEliminated;

            notebookUI?.BindLocalPlayer(_localPlayer);
            HandleHealthChanged(0f, _localPlayer.Health.Value);
        }

        private void OnDestroy()
        {
            if (_localPlayer != null)
            {
                _localPlayer.OnLocalRoleAssigned -= HandleRoleAssigned;
                _localPlayer.Health.OnValueChanged -= HandleHealthChanged;
                _localPlayer.OnHeartbeatWarning -= HandleHeartbeatWarning;
                _localPlayer.OnDeathNoteEliminated -= HandleDeathNoteEliminated;
            }

            if (MatchManager.Instance != null && _subscribedToMatchManager)
            {
                MatchManager.Instance.OnKillFeedReceived -= HandleKillFeedReceived;
            }
        }

        private void HandleDesktopShortcutsAndCursor()
        {
            if (_localPlayer == null || MatchManager.Instance == null) return;

            MatchPhase phase = MatchManager.Instance.CurrentPhase.Value;
            bool isPlaying = phase == MatchPhase.Playing;
            bool notebookOpen = notebookUI != null && notebookUI.IsOpen;

            if (crosshairRoot != null)
            {
                crosshairRoot.SetActive(isPlaying && _localPlayer.IsAlive.Value && _localPlayer.LocalRole == PlayerRole.Human && !notebookOpen);
            }

            if (mobileControlsRoot != null)
            {
                mobileControlsRoot.SetActive(isPlaying && _localPlayer.IsAlive.Value && !notebookOpen);
            }

            bool showRoleActions = isPlaying && _localPlayer.IsAlive.Value && !notebookOpen;
            if (humanControlsRoot != null)
            {
                humanControlsRoot.SetActive(showRoleActions && _localPlayer.LocalRole == PlayerRole.Human);
            }
            if (noteUserControlsRoot != null)
            {
                noteUserControlsRoot.SetActive(showRoleActions && _localPlayer.LocalRole == PlayerRole.NoteUser);
            }

            Keyboard kb = Keyboard.current;
            if (isPlaying && _localPlayer.LocalRole == PlayerRole.NoteUser && kb != null && kb.nKey.wasPressedThisFrame)
            {
                notebookUI?.ToggleNotebook();
                notebookOpen = notebookUI != null && notebookUI.IsOpen;
            }
            if (kb != null && kb.bKey.wasPressedThisFrame && !notebookOpen)
            {
                OnCycleBotModeClicked();
            }

            if (!isPlaying || notebookOpen)
            {
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked
                     && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void HandleRoleAssigned(PlayerRole role, string alias)
        {
            if (roleText != null)
            {
                roleText.text = role == PlayerRole.NoteUser
                    ? "ROLE: NOTE USER  (Press N for Notebook)"
                    : $"ROLE: HUMAN  |  ALIAS: {alias}";
            }

            if (humanControlsRoot != null) humanControlsRoot.SetActive(role == PlayerRole.Human);
            if (noteUserControlsRoot != null) noteUserControlsRoot.SetActive(role == PlayerRole.NoteUser);
        }

        private void HandleHealthChanged(float previous, float next)
        {
            if (healthText != null)
            {
                healthText.text = $"HP: {Mathf.CeilToInt(next)}";
            }
        }

        private void HandleHeartbeatWarning(float delaySeconds)
        {
            _heartbeatTimer = delaySeconds;
            if (heartbeatWarningRoot != null)
            {
                heartbeatWarningRoot.SetActive(true);
            }
        }

        private void HandleDeathNoteEliminated(DeathCauseType cause)
        {
            _lastDeathCause = DeathNoteCauses.Get(cause);
            _deathScreenTimer = 4.2f;
        }

        private void OnGUI()
        {
            if (_deathScreenTimer <= 0f) return;

            float alpha = Mathf.Clamp01(_deathScreenTimer * 1.5f);
            Color prev = GUI.color;

            // Dark dramatic Among Us-style backdrop
            GUI.color = new Color(0.05f, 0.02f, 0.03f, 0.85f * alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            float cardW = Mathf.Min(720f, Screen.width * 0.88f);
            float cardH = 260f;
            float x = (Screen.width - cardW) * 0.5f;
            float y = (Screen.height - cardH) * 0.5f;

            // Accent border + dark card
            GUI.color = new Color(_lastDeathCause.Accent.r, _lastDeathCause.Accent.g, _lastDeathCause.Accent.b, alpha);
            GUI.DrawTexture(new Rect(x - 4f, y - 4f, cardW + 8f, cardH + 8f), Texture2D.whiteTexture);

            GUI.color = new Color(0.09f, 0.09f, 0.11f, 0.96f * alpha);
            GUI.DrawTexture(new Rect(x, y, cardW, cardH), Texture2D.whiteTexture);

            GUI.color = new Color(1f, 1f, 1f, alpha);
            var tagStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold
            };
            tagStyle.normal.textColor = new Color(0.85f, 0.85f, 0.88f);
            GUI.Label(new Rect(x, y + 22f, cardW, 32f), "ELIMINATED BY THE DEATH NOTE", tagStyle);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 36,
                fontStyle = FontStyle.Bold
            };
            titleStyle.normal.textColor = _lastDeathCause.Accent;
            GUI.Label(new Rect(x + 20f, y + 72f, cardW - 40f, 64f), _lastDeathCause.Headline, titleStyle);

            var detailStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
                wordWrap = true
            };
            detailStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(x + 36f, y + 148f, cardW - 72f, 80f), _lastDeathCause.Detail, detailStyle);

            GUI.color = prev;
        }

        private void HandleKillFeedReceived(string message)
        {
            _killFeedLines.Enqueue(message);
            while (_killFeedLines.Count > 4) _killFeedLines.Dequeue();

            if (killFeedText != null)
            {
                killFeedText.text = string.Join("\n", _killFeedLines);
            }
            _killFeedClearTimer = 6f;
        }

        private void UpdateMatchHUD()
        {
            if (MatchManager.Instance == null) return;

            if (timerText != null)
            {
                float t = MatchManager.Instance.RemainingTime.Value;
                int mins = Mathf.FloorToInt(t / 60f);
                int secs = Mathf.FloorToInt(t % 60f);
                timerText.text = $"{mins:00}:{secs:00}";
            }

            if (aliveCountsText != null)
            {
                string botLabel = MatchManager.Instance.BotMode.Value switch
                {
                    BotBehaviorMode.StandStill => "Stand Still",
                    BotBehaviorMode.PatrolOnly => "Patrol Only",
                    _ => "Normal"
                };
                aliveCountsText.text = $"Humans: {MatchManager.Instance.AliveHumansCount.Value}  |  Note Users: {MatchManager.Instance.AliveNoteUsersCount.Value}  |  Bots: {botLabel} [B]";
                if (botModeButtonText != null) botModeButtonText.text = $"Bots: {botLabel} (B)";
            }

            MatchPhase phase = MatchManager.Instance.CurrentPhase.Value;
            if (lobbyButtonsRoot != null)
            {
                lobbyButtonsRoot.SetActive(phase == MatchPhase.Lobby || phase == MatchPhase.Ended);
            }

            if (matchBannerText != null)
            {
                WinTeam winner = MatchManager.Instance.Winner.Value;
                matchBannerText.text = phase switch
                {
                    MatchPhase.Lobby => "LOBBY - Click Host, then Start Match",
                    MatchPhase.RoleAssignment => "ASSIGNING ROLES...",
                    MatchPhase.Ended => winner == WinTeam.Humans ? "HUMANS WIN! (Start Match to Replay)" : "NOTE USER WINS! (Start Match to Replay)",
                    _ => string.Empty
                };
            }
        }

        public void OnStartHostClicked() => NetworkManager.Singleton?.StartHost();
        public void OnStartClientClicked() => NetworkManager.Singleton?.StartClient();

        public void OnStartMatchClicked()
        {
            if (NetworkManager.Singleton == null) return;

            if (!NetworkManager.Singleton.IsListening)
            {
                if (!NetworkManager.Singleton.StartHost())
                {
                    if (matchBannerText != null) matchBannerText.text = "Failed to start Host!";
                    return;
                }
            }

            StartCoroutine(WaitAndStartMatchRoutine());
        }

        private IEnumerator WaitAndStartMatchRoutine()
        {
            float timeout = 3f;
            while (timeout > 0f && (MatchManager.Instance == null || !MatchManager.Instance.IsSpawned || MatchManager.Instance.GetRegisteredPlayers().Count == 0))
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            if (MatchManager.Instance != null && MatchManager.Instance.IsSpawned)
            {
                MatchManager.Instance.RequestStartMatchServerRpc();
            }
            else if (matchBannerText != null)
            {
                matchBannerText.text = "MatchManager not spawned! Re-run DeathNoteBR -> Build.";
            }
        }

        public void OnNotebookButtonClicked() => notebookUI?.ToggleNotebook();
        public void OnCrouchButtonClicked() => MobileTouchInput.Instance?.ToggleCrouch();
        public void OnAimButtonClicked() => MobileTouchInput.Instance?.ToggleAim();
        public void OnCycleBotModeClicked()
        {
            if (MatchManager.Instance != null && MatchManager.Instance.IsSpawned)
            {
                MatchManager.Instance.CycleBotModeServerRpc();
            }
        }
    }
}
