using DeathNoteBR.Core;
using DeathNoteBR.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeathNoteBR.NoteUser
{
    /// <summary>
    /// MVP Parchment Keyboard UI for Note Users to type a Human's 4-6 letter Alias and submit it.
    /// </summary>
    public class NotebookUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TMP_Text enteredNameText;
        [SerializeField] private TMP_Text feedbackText;

        private const int MaxAliasLength = 8;

        private PlayerNetworkState _localPlayer;
        private KillValidator _killValidator;
        private string _currentBuffer = string.Empty;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        public void BindLocalPlayer(PlayerNetworkState player)
        {
            if (_localPlayer != null)
            {
                _localPlayer.IsAlive.OnValueChanged -= HandleAliveChanged;
            }
            if (_killValidator != null)
            {
                _killValidator.OnNotebookSubmissionResult -= HandleSubmissionResult;
            }

            _localPlayer = player;
            _killValidator = player != null ? player.GetComponent<KillValidator>() : null;

            if (_localPlayer != null)
            {
                _localPlayer.IsAlive.OnValueChanged += HandleAliveChanged;
            }
            if (_killValidator != null)
            {
                _killValidator.OnNotebookSubmissionResult += HandleSubmissionResult;
            }

            CloseNotebook();
        }

        private void HandleAliveChanged(bool prev, bool next)
        {
            if (!next && _isOpen) CloseNotebook();
        }

        private void OnDestroy()
        {
            if (_localPlayer != null) _localPlayer.IsAlive.OnValueChanged -= HandleAliveChanged;
            if (_killValidator != null) _killValidator.OnNotebookSubmissionResult -= HandleSubmissionResult;
        }

        public void ToggleNotebook()
        {
            if (_localPlayer == null || !_localPlayer.IsAlive.Value) return;
            if (_localPlayer.LocalRole != PlayerRole.NoteUser) return;

            if (_isOpen) CloseNotebook();
            else OpenNotebook();
        }

        public void OpenNotebook()
        {
            _isOpen = true;
            _currentBuffer = string.Empty;
            RefreshDisplay();
            if (feedbackText != null) feedbackText.text = string.Empty;
            if (panelRoot != null) panelRoot.SetActive(true);
            _killValidator?.SetNotebookOpenServerRpc(true);
        }

        public void CloseNotebook()
        {
            _isOpen = false;
            if (panelRoot != null) panelRoot.SetActive(false);
            _killValidator?.SetNotebookOpenServerRpc(false);
        }

        /// <summary>
        /// Hooked up to on-screen Parchment Keyboard letter buttons (A-Z).
        /// </summary>
        public void PressLetter(string letter)
        {
            if (!_isOpen || string.IsNullOrEmpty(letter)) return;
            if (_currentBuffer.Length >= MaxAliasLength) return;

            _currentBuffer += letter.ToUpperInvariant()[0];
            RefreshDisplay();
        }

        public void PressBackspace()
        {
            if (!_isOpen || _currentBuffer.Length == 0) return;
            _currentBuffer = _currentBuffer.Substring(0, _currentBuffer.Length - 1);
            RefreshDisplay();
        }

        public void PressClear()
        {
            if (!_isOpen) return;
            _currentBuffer = string.Empty;
            RefreshDisplay();
        }

        public void PressSubmit()
        {
            if (!_isOpen || _killValidator == null) return;
            _killValidator.SubmitNotebookNameServerRpc(_currentBuffer);
        }

        private void HandleSubmissionResult(bool success, string message)
        {
            if (feedbackText != null)
            {
                feedbackText.text = message;
            }

            if (success)
            {
                _currentBuffer = string.Empty;
                RefreshDisplay();
            }
        }

        private void RefreshDisplay()
        {
            if (enteredNameText != null)
            {
                enteredNameText.text = _currentBuffer;
            }
        }

        private void Update()
        {
            if (!_isOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            for (Key k = Key.A; k <= Key.Z; k++)
            {
                if (kb[k].wasPressedThisFrame)
                {
                    PressLetter(k.ToString());
                }
            }

            if (kb.backspaceKey.wasPressedThisFrame) PressBackspace();
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) PressSubmit();
            if (kb.escapeKey.wasPressedThisFrame) CloseNotebook();
        }
    }
}
