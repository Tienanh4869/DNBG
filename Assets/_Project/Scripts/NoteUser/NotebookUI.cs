using System.Collections.Generic;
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

        // Realistic open-book & live ink drawing state
        private Texture2D _inkCanvasTex;
        private Texture2D _quillTex;
        private Vector2? _lastDrawPx;
        private Vector2 _lastQuillPos;
        private float _quillWriteTimer;
        private readonly List<string> _writtenHistory = new();
        private string _lastFeedback = string.Empty;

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
            _quillWriteTimer = 0.35f;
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
            _quillWriteTimer = 0.75f;
            _killValidator.SubmitNotebookNameServerRpc(_currentBuffer);
        }

        private void HandleSubmissionResult(bool success, string message)
        {
            _lastFeedback = message;
            if (feedbackText != null)
            {
                feedbackText.text = message;
            }

            if (success)
            {
                if (!string.IsNullOrEmpty(_currentBuffer))
                {
                    _writtenHistory.Add(_currentBuffer);
                }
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
            if (_quillWriteTimer > 0f) _quillWriteTimer -= Time.deltaTime;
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

        private void EnsureInkCanvas()
        {
            if (_inkCanvasTex != null) return;
            const int w = 420, h = 280;
            _inkCanvasTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            ClearInkCanvas();
        }

        public void ClearInkCanvas()
        {
            if (_inkCanvasTex == null) return;
            Color paper = new Color(0.93f, 0.89f, 0.78f, 1f);
            Color line = new Color(0.76f, 0.72f, 0.63f, 1f);
            for (int y = 0; y < _inkCanvasTex.height; y++)
            {
                bool isLine = (y > 20 && y < _inkCanvasTex.height - 20 && y % 28 == 0);
                for (int x = 0; x < _inkCanvasTex.width; x++)
                {
                    _inkCanvasTex.SetPixel(x, y, isLine ? line : paper);
                }
            }
            _inkCanvasTex.Apply();
        }

        private void DrawInkStroke(Vector2 fromPx, Vector2 toPx)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(fromPx, toPx)));
            Color ink = new Color(0.06f, 0.06f, 0.08f, 1f);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(fromPx, toPx, (float)i / steps);
                int cx = Mathf.RoundToInt(p.x);
                int cy = Mathf.RoundToInt(p.y);
                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        if (dx * dx + dy * dy > 5) continue;
                        int px = cx + dx;
                        int py = cy + dy;
                        if (px >= 0 && px < _inkCanvasTex.width && py >= 0 && py < _inkCanvasTex.height)
                        {
                            _inkCanvasTex.SetPixel(px, py, ink);
                        }
                    }
                }
            }
            _inkCanvasTex.Apply();
        }

        private void OnGUI()
        {
            if (!_isOpen)
            {
                _lastDrawPx = null;
                return;
            }

            EnsureInkCanvas();

            float bookW = Mathf.Min(860f, Screen.width * 0.86f);
            float bookH = 310f;
            float bookX = (Screen.width - bookW) * 0.5f;
            float bookY = Mathf.Max(16f, Screen.height * 0.06f);
            float halfW = bookW * 0.5f;

            Color prev = GUI.color;

            // Black leather cover border
            GUI.color = new Color(0.05f, 0.05f, 0.06f, 0.98f);
            GUI.DrawTexture(new Rect(bookX - 10f, bookY - 10f, bookW + 20f, bookH + 20f), Texture2D.whiteTexture);

            // Left Page (Authentic Black Death Note Rules Page + Silver Border)
            GUI.color = new Color(0.06f, 0.06f, 0.07f, 1f);
            GUI.DrawTexture(new Rect(bookX, bookY, halfW - 4f, bookH), Texture2D.whiteTexture);
            GUI.color = new Color(0.75f, 0.75f, 0.78f, 0.65f);
            GUI.DrawTexture(new Rect(bookX + 10f, bookY + 10f, halfW - 24f, 1.5f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(bookX + 10f, bookY + bookH - 12f, halfW - 24f, 1.5f), Texture2D.whiteTexture);

            // Center Spine Shadow & Bookmark Ribbon
            GUI.color = new Color(0.18f, 0.16f, 0.14f, 0.9f);
            GUI.DrawTexture(new Rect(bookX + halfW - 6f, bookY, 12f, bookH), Texture2D.whiteTexture);
            GUI.color = new Color(0.08f, 0.08f, 0.10f, 1f);
            GUI.DrawTexture(new Rect(bookX + halfW - 3f, bookY + bookH, 6f, 24f), Texture2D.whiteTexture);

            // Right Page (Live Ink Drawing Canvas)
            Rect rightPage = new Rect(bookX + halfW + 4f, bookY, halfW - 4f, bookH);
            GUI.color = Color.white;
            GUI.DrawTexture(rightPage, _inkCanvasTex);

            // Handle mouse/touch drawing on the right page
            Event e = Event.current;
            bool isDrawing = false;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && rightPage.Contains(e.mousePosition))
            {
                float nx = (e.mousePosition.x - rightPage.x) / rightPage.width;
                float ny = 1f - ((e.mousePosition.y - rightPage.y) / rightPage.height);
                Vector2 px = new Vector2(nx * _inkCanvasTex.width, ny * _inkCanvasTex.height);
                DrawInkStroke(_lastDrawPx ?? px, px);
                _lastDrawPx = px;
                _lastQuillPos = e.mousePosition;
                isDrawing = true;
            }
            else if (e.type == EventType.MouseUp)
            {
                _lastDrawPx = null;
            }

            // Left Page Text: White Rules on Black Page
            var ruleTitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 18, fontStyle = FontStyle.Bold };
            ruleTitle.normal.textColor = Color.white;
            GUI.Label(new Rect(bookX + 16f, bookY + 18f, halfW - 32f, 28f), "DEATH NOTE — How to use it", ruleTitle);

            var ruleBody = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            ruleBody.normal.textColor = new Color(0.86f, 0.86f, 0.88f);
            GUI.Label(new Rect(bookX + 18f, bookY + 52f, halfW - 36f, 95f),
                "1. The human whose name is written in this note shall die.\n2. Draw or type their alias on the right page and press WRITE.", ruleBody);

            GUI.Label(new Rect(bookX + 18f, bookY + 152f, halfW - 36f, 24f), "WRITTEN NAMES:", ruleTitle);
            string historyText = _writtenHistory.Count > 0 ? string.Join(", ", _writtenHistory) : "(None yet)";
            GUI.Label(new Rect(bookX + 18f, bookY + 182f, halfW - 36f, 110f), historyText, ruleBody);

            // Right Page Overlay: Current Typed Alias + Clear Ink Button
            var inkTitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 26, fontStyle = FontStyle.Bold };
            inkTitle.normal.textColor = new Color(0.08f, 0.08f, 0.10f);
            GUI.Label(new Rect(rightPage.x + 12f, rightPage.y + 10f, rightPage.width - 24f, 36f),
                string.IsNullOrEmpty(_currentBuffer) ? "(Draw or Type Alias)" : _currentBuffer, inkTitle);

            if (GUI.Button(new Rect(rightPage.xMax - 104f, rightPage.yMax - 38f, 92f, 28f), "Clear Ink"))
            {
                ClearInkCanvas();
            }

            // Animated White Feather Quill Pen
            DrawAnimatedQuill(rightPage, isDrawing);

            GUI.color = prev;
        }

        private void DrawAnimatedQuill(Rect rightPage, bool isDrawing)
        {
            if (_quillTex == null) _quillTex = CreateFeatherQuillTexture();

            Vector2 tipPos = isDrawing && _lastQuillPos != Vector2.zero
                ? _lastQuillPos
                : new Vector2(rightPage.x + rightPage.width * 0.48f, rightPage.y + 62f);

            float angle = -28f;
            if (_quillWriteTimer > 0f || isDrawing)
            {
                float t = Time.time * 22f;
                tipPos += new Vector2(Mathf.Sin(t) * 14f, Mathf.Cos(t * 1.4f) * 5f);
                angle = -28f + Mathf.Sin(t * 1.2f) * 10f;
            }

            Matrix4x4 prevMat = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, tipPos);
            GUI.color = Color.white;
            // Draw quill so its nib (bottom-left of texture) sits right at tipPos
            GUI.DrawTexture(new Rect(tipPos.x - 6f, tipPos.y - 128f, 134f, 134f), _quillTex);
            GUI.matrix = prevMat;
        }

        private static Texture2D CreateFeatherQuillTexture()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }

            // Diagonal shaft from bottom-left (nib) to top-right (feather tip)
            for (int i = 4; i < 118; i++)
            {
                int cx = i;
                int cy = i;
                Color shaft = i < 14 ? new Color(0.18f, 0.18f, 0.20f, 1f) : new Color(0.92f, 0.90f, 0.82f, 1f);
                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        if (dx * dx + dy * dy <= 4 && cx + dx >= 0 && cx + dx < s && cy + dy >= 0 && cy + dy < s)
                            tex.SetPixel(cx + dx, cy + dy, shaft);
                    }
                }

                // White feather vane along upper 70% of shaft
                if (i > 36)
                {
                    float w = Mathf.Sin(((i - 36f) / 82f) * Mathf.PI) * 18f;
                    int span = Mathf.RoundToInt(w);
                    for (int off = -span; off <= span; off++)
                    {
                        int px = cx - off;
                        int py = cy + off;
                        if (px >= 0 && px < s && py >= 0 && py < s)
                        {
                            float shade = 0.94f + (off > 0 ? 0.04f : -0.04f);
                            tex.SetPixel(px, py, new Color(shade, shade, 0.97f, 0.96f));
                        }
                    }
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
