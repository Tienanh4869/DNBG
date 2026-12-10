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
        private Texture2D _bookFrameTex;
        private Texture2D _closedCoverTex;
        private Texture2D[] _bookAnimFrames;
        private bool _spritesLoaded;
        private Vector2? _lastDrawPx;
        private Vector2 _lastQuillPos;
        private float _quillWriteTimer;
        private float _bookOpenAnim; // 0 = closed, 1 = fully open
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
            _bookOpenAnim = Mathf.MoveTowards(_bookOpenAnim, _isOpen ? 1f : 0f, Time.deltaTime * 2.4f);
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
            for (int y = 0; y < _inkCanvasTex.height; y++)
            {
                for (int x = 0; x < _inkCanvasTex.width; x++)
                {
                    _inkCanvasTex.SetPixel(x, y, Color.clear);
                }
            }
            _inkCanvasTex.Apply();
        }

        private void EnsureBookSpritesLoaded()
        {
            if (_spritesLoaded) return;
            _spritesLoaded = true;

            Texture2D openTex = Resources.Load<Texture2D>("DeathNoteUI/BookOpen");
            if (openTex != null) _bookFrameTex = openTex;

            _bookAnimFrames = new Texture2D[8];
            for (int i = 0; i < 8; i++)
            {
                _bookAnimFrames[i] = Resources.Load<Texture2D>($"DeathNoteUI/BookFrame_{i}");
            }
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
            if (!_isOpen && _bookOpenAnim <= 0.01f)
            {
                _lastDrawPx = null;
                return;
            }

            EnsureInkCanvas();
            EnsureBookSpritesLoaded();
            if (_bookFrameTex == null) _bookFrameTex = CreateGothicBookFrameTexture();
            if (_closedCoverTex == null) _closedCoverTex = CreateClosedCoverTexture();

            float maxW = Mathf.Min(920f, Screen.width * 0.90f);
            float maxH = Mathf.Min(460f, Screen.height * 0.54f);
            float openT = Mathf.SmoothStep(0f, 1f, _bookOpenAnim);

            // Compute exact aspect-fitted rectangle so content always stays inside the book pages
            Texture2D activeTex = openT < 0.95f
                ? ((_bookAnimFrames != null && _bookAnimFrames[Mathf.Clamp(_isOpen ? Mathf.FloorToInt(openT * 7f) : 7, 0, 7)] != null)
                    ? _bookAnimFrames[Mathf.Clamp(_isOpen ? Mathf.FloorToInt(openT * 7f) : 7, 0, 7)]
                    : _closedCoverTex)
                : _bookFrameTex;

            float texAspect = (activeTex != null && activeTex.height > 0) ? (float)activeTex.width / activeTex.height : 1.77f;
            float drawW = maxW;
            float drawH = drawW / texAspect;
            if (drawH > maxH)
            {
                drawH = maxH;
                drawW = drawH * texAspect;
            }

            float scale = Mathf.Lerp(0.86f, 1f, openT);
            drawW *= scale;
            drawH *= scale;
            float bookX = (Screen.width - drawW) * 0.5f;
            float bookY = Mathf.Max(8f, Screen.height * 0.03f) + (1f - openT) * 18f;
            Rect bookRect = new Rect(bookX, bookY, drawW, drawH);

            Color prev = GUI.color;

            // Subtle dark-crimson aura during open/close transition
            if (openT > 0.05f && openT < 0.95f)
            {
                GUI.color = new Color(0.55f, 0.10f, 0.22f, 0.28f * Mathf.Sin(openT * Mathf.PI));
                GUI.DrawTexture(new Rect(bookX - 16f, bookY - 12f, drawW + 32f, drawH + 24f), Texture2D.whiteTexture);
            }

            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(openT * 1.4f));
            GUI.DrawTexture(bookRect, activeTex, ScaleMode.StretchToFill);

            if (openT < 0.95f)
            {
                GUI.color = prev;
                return;
            }

            // Inner page rects strictly mapped to BookOpen.png's left & right parchment pages
            Rect leftPage = new Rect(bookX + drawW * 0.145f, bookY + drawH * 0.13f, drawW * 0.330f, drawH * 0.72f);
            Rect rightPage = new Rect(bookX + drawW * 0.525f, bookY + drawH * 0.13f, drawW * 0.330f, drawH * 0.72f);

            // Right Page (Live Ink Drawing Canvas)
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

            // Left Page Text: Death Note Rules & Written Names on Cream Parchment
            var ruleTitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 17, fontStyle = FontStyle.Bold };
            ruleTitle.normal.textColor = new Color(0.14f, 0.10f, 0.08f);
            GUI.Label(new Rect(leftPage.x + 8f, leftPage.y + 8f, leftPage.width - 16f, 26f), "DEATH NOTE — RULES", ruleTitle);

            var ruleBody = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            ruleBody.normal.textColor = new Color(0.24f, 0.19f, 0.15f);
            GUI.Label(new Rect(leftPage.x + 12f, leftPage.y + 38f, leftPage.width - 24f, 84f),
                "1. The human whose name is written in this note shall die.\n2. Draw or type their alias on the right page and press WRITE.", ruleBody);

            GUI.Label(new Rect(leftPage.x + 12f, leftPage.y + 124f, leftPage.width - 24f, 24f), "WRITTEN NAMES:", ruleTitle);
            string historyText = _writtenHistory.Count > 0 ? string.Join(", ", _writtenHistory) : "(None yet)";
            GUI.Label(new Rect(leftPage.x + 12f, leftPage.y + 150f, leftPage.width - 24f, 80f), historyText, ruleBody);

            // Right Page Overlay: Current Typed Alias + Clear Ink Button
            var inkTitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 24, fontStyle = FontStyle.Bold };
            inkTitle.normal.textColor = new Color(0.08f, 0.08f, 0.10f);
            GUI.Label(new Rect(rightPage.x + 10f, rightPage.y + 6f, rightPage.width - 20f, 34f),
                string.IsNullOrEmpty(_currentBuffer) ? "(Draw or Type Alias)" : _currentBuffer, inkTitle);

            if (GUI.Button(new Rect(rightPage.xMax - 96f, rightPage.yMax - 32f, 88f, 26f), "Clear Ink"))
            {
                ClearInkCanvas();
            }

            // Animated White Feather Quill Pen
            DrawAnimatedQuill(rightPage, isDrawing);

            GUI.color = prev;
        }

        private static Texture2D CreateGothicBookFrameTexture()
        {
            const int w = 512, h = 320;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };

            Color outline = new Color(0.05f, 0.04f, 0.05f, 1f);
            Color leather = new Color(0.18f, 0.14f, 0.12f, 1f);
            Color leatherDark = new Color(0.10f, 0.08f, 0.07f, 1f);
            Color pageEdge = new Color(0.72f, 0.64f, 0.50f, 1f);
            Color pageBase = new Color(0.92f, 0.86f, 0.72f, 1f);
            Color lineCol = new Color(0.76f, 0.69f, 0.56f, 1f);
            Color metal = new Color(0.46f, 0.47f, 0.50f, 1f);
            Color metalDark = new Color(0.24f, 0.25f, 0.28f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }

            // Outer dark weathered leather cover
            DrawPixRect(tex, 16, 12, w - 32, h - 24, outline);
            DrawPixRect(tex, 20, 16, w - 40, h - 32, leather);
            DrawPixRect(tex, 24, 20, 10, h - 40, leatherDark);
            DrawPixRect(tex, w - 34, 20, 10, h - 40, leatherDark);

            // Layered page edges + aged parchment with subtle watercolor staining
            DrawPixRect(tex, 32, 22, w - 64, h - 44, outline);
            DrawPixRect(tex, 34, 24, w - 68, h - 48, pageEdge);
            for (int y = 28; y < h - 26; y++)
            {
                bool isLine = (y > 44 && y < h - 44 && y % 18 == 0);
                for (int x = 38; x < w - 38; x++)
                {
                    float stain = Mathf.Sin(x * 0.03f) * Mathf.Cos(y * 0.04f) * 0.035f;
                    float spineDist = Mathf.Abs(x - w * 0.5f);
                    float spineShade = spineDist < 22f ? (1f - spineDist / 22f) * 0.22f : 0f;
                    Color c = isLine ? lineCol : pageBase;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01(c.r + stain - spineShade),
                        Mathf.Clamp01(c.g + stain - spineShade),
                        Mathf.Clamp01(c.b + stain - spineShade), 1f));
                }
            }

            // Center spine crease
            DrawPixRect(tex, w / 2 - 2, 22, 4, h - 44, outline);

            // 4 Ornate Silver/Gunmetal Corner Brackets with Skull motifs
            DrawCornerBracket(tex, 16, h - 54, 38, 38, metal, metalDark, outline);
            DrawCornerBracket(tex, w - 54, h - 54, 38, 38, metal, metalDark, outline);
            DrawCornerBracket(tex, 16, 12, 38, 38, metal, metalDark, outline);
            DrawCornerBracket(tex, w - 54, 12, 38, 38, metal, metalDark, outline);

            // Curved Black Bookmark Ribbon draping down center spine
            for (int y = 58; y < h - 26; y++)
            {
                float t = (float)(y - 58) / (h - 84);
                int rx = Mathf.RoundToInt(w * 0.5f + Mathf.Sin(t * Mathf.PI * 1.4f) * 10f);
                DrawPixRect(tex, rx - 5, y, 10, 2, outline);
                DrawPixRect(tex, rx - 3, y, 6, 2, new Color(0.14f, 0.14f, 0.16f));
            }

            tex.Apply();
            return tex;
        }

        private static void DrawCornerBracket(Texture2D tex, int x0, int y0, int bw, int bh, Color metal, Color dark, Color outline)
        {
            DrawPixRect(tex, x0, y0, bw, bh, outline);
            DrawPixRect(tex, x0 + 2, y0 + 2, bw - 4, bh - 4, metal);
            DrawPixRect(tex, x0 + 5, y0 + 5, bw - 10, bh - 10, dark);
            // Tiny skull icon inside corner plate
            int cx = x0 + bw / 2;
            int cy = y0 + bh / 2;
            DrawPixRect(tex, cx - 5, cy - 3, 10, 8, new Color(0.78f, 0.78f, 0.80f));
            DrawPixRect(tex, cx - 3, cy, 2, 2, outline);
            DrawPixRect(tex, cx + 1, cy, 2, 2, outline);
        }

        private static Texture2D CreateClosedCoverTexture()
        {
            const int w = 256, h = 320;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color outline = new Color(0.05f, 0.04f, 0.05f, 1f);
            Color leather = new Color(0.12f, 0.11f, 0.13f, 1f);
            Color spine = new Color(0.18f, 0.16f, 0.19f, 1f);
            Color metal = new Color(0.46f, 0.47f, 0.50f, 1f);
            Color metalDark = new Color(0.24f, 0.25f, 0.28f, 1f);

            DrawPixRect(tex, 0, 0, w, h, outline);
            DrawPixRect(tex, 4, 4, w - 8, h - 8, leather);
            DrawPixRect(tex, 6, 6, 26, h - 12, spine);
            DrawCornerBracket(tex, w - 42, h - 42, 36, 36, metal, metalDark, outline);
            DrawCornerBracket(tex, w - 42, 6, 36, 36, metal, metalDark, outline);
            tex.Apply();
            return tex;
        }

        private static void DrawPixRect(Texture2D tex, int x0, int y0, int rw, int rh, Color c)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(tex.height, y0 + rh); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(tex.width, x0 + rw); x++)
                    tex.SetPixel(x, y, c);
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
