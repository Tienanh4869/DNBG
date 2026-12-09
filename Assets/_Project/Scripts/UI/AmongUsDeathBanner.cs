using DeathNoteBR.NoteUser;
using UnityEngine;

namespace DeathNoteBR.UI
{
    /// <summary>
    /// Procedural Among Us-style animated kill cutscene overlay for Death Note eliminations.
    /// Draws the iconic red/cream jagged speed-slash banner, Kira vs Victim characters,
    /// and cause-specific impact animation (falling brick, lightning, crate, heart attack, poison).
    /// </summary>
    public static class AmongUsDeathBanner
    {
        private static Texture2D _slashTex;
        private static AudioClip _killStingClip;

        public static void PlayKillSting()
        {
            if (_killStingClip == null) _killStingClip = CreateKillStingClip();
            if (Camera.main != null)
            {
                AudioSource.PlayClipAtPoint(_killStingClip, Camera.main.transform.position, 0.85f);
            }
        }

        public static void Draw(DeathCauseInfo cause, float timer, float totalDuration)
        {
            if (timer <= 0f) return;

            if (_slashTex == null) _slashTex = CreateSlashTexture();

            float elapsed = totalDuration - timer;
            float alpha = Mathf.Clamp01(timer * 1.6f);
            float openT = Mathf.Clamp01(elapsed / 0.14f);
            float impactT = Mathf.InverseLerp(0.30f, 0.72f, elapsed);
            bool impacted = elapsed >= 0.72f;

            // Screen shake right at impact (0.72s - 0.95s)
            float shake = (elapsed >= 0.72f && elapsed <= 0.96f) ? Mathf.Sin(elapsed * 90f) * 8f : 0f;

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            // Fullscreen dark dim
            GUI.color = new Color(0.03f, 0.01f, 0.02f, 0.78f * alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            // Center Among Us Red/Cream Slash Band
            float bandH = Mathf.Min(280f, Screen.height * 0.38f) * openT;
            float bandY = Screen.height * 0.44f - bandH * 0.5f + shake;
            float cx = Screen.width * 0.5f;

            // Black outline bars top & bottom of slash band
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, bandY - 6f, Screen.width, bandH + 12f), Texture2D.whiteTexture);

            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(0f, bandY, Screen.width, bandH), _slashTex);

            if (openT > 0.7f)
            {
                float kiraX = Mathf.Lerp(cx - 320f, cx - 150f, Mathf.Clamp01(elapsed / 0.28f));
                float charY = bandY + bandH * 0.52f;
                float victimX = cx + 150f;

                // Draw Kira on the left (holding Death Note)
                DrawBlockyCharacter(kiraX, charY, isKira: true, 0f, Color.white, alpha);

                // Draw Victim + Cause Animation on the right
                float victimRot = impacted ? 82f : 0f;
                float victimY = impacted ? charY + 26f : charY;
                Color victimTint = Color.white;
                if (impacted && cause.Type == DeathCauseType.PoisonCollapse) victimTint = new Color(0.75f, 0.45f, 0.95f);
                if (impacted && cause.Type == DeathCauseType.LightningStrike) victimTint = new Color(0.6f, 0.95f, 1f);

                DrawBlockyCharacter(victimX, victimY, isKira: false, victimRot, victimTint, alpha);

                // Cause-specific prop/effect
                DrawCauseAnimation(cause.Type, victimX, charY, bandY, impactT, impacted, elapsed, alpha);

                // Impact comic flash lines
                if (elapsed >= 0.70f && elapsed <= 0.88f)
                {
                    GUI.color = new Color(1f, 0.96f, 0.65f, 0.85f);
                    GUI.DrawTexture(new Rect(victimX - 42f, charY - 42f, 84f, 84f), Texture2D.whiteTexture);
                }
            }

            // Cause Text Banner below slash band
            float textY = bandY + bandH + 26f;
            var headerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold
            };
            headerStyle.normal.textColor = new Color(0.92f, 0.92f, 0.95f, alpha);
            GUI.Label(new Rect(0f, textY, Screen.width, 30f), "ELIMINATED BY THE DEATH NOTE", headerStyle);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 36,
                fontStyle = FontStyle.Bold
            };
            titleStyle.normal.textColor = new Color(cause.Accent.r, cause.Accent.g, cause.Accent.b, alpha);
            GUI.Label(new Rect(0f, textY + 34f, Screen.width, 48f), cause.Headline, titleStyle);

            var detailStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 21,
                wordWrap = true
            };
            detailStyle.normal.textColor = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(cx - 340f, textY + 86f, 680f, 60f), cause.Detail, detailStyle);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private static void DrawBlockyCharacter(float cx, float cy, bool isKira, float angleDeg, Color tint, float alpha)
        {
            Matrix4x4 prev = GUI.matrix;
            GUIUtility.RotateAroundPivot(angleDeg, new Vector2(cx, cy));

            Color suit = (isKira ? new Color(0.11f, 0.12f, 0.14f) : new Color(0.86f, 0.88f, 0.91f)) * tint;
            Color skin = new Color(0.86f, 0.70f, 0.56f) * tint;
            Color hair = (isKira ? new Color(0.42f, 0.25f, 0.13f) : new Color(0.18f, 0.19f, 0.22f)) * tint;

            // Black outline
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(cx - 28f, cy - 68f, 56f, 126f), Texture2D.whiteTexture);

            // Legs
            GUI.color = new Color(suit.r * 0.85f, suit.g * 0.85f, suit.b * 0.85f, alpha);
            GUI.DrawTexture(new Rect(cx - 20f, cy + 20f, 16f, 34f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + 4f, cy + 20f, 16f, 34f), Texture2D.whiteTexture);

            // Torso
            GUI.color = new Color(suit.r, suit.g, suit.b, alpha);
            GUI.DrawTexture(new Rect(cx - 24f, cy - 26f, 48f, 48f), Texture2D.whiteTexture);

            if (isKira)
            {
                // White shirt + dark tie + Death Note in hand
                GUI.color = new Color(0.92f, 0.92f, 0.92f, alpha);
                GUI.DrawTexture(new Rect(cx - 6f, cy - 26f, 12f, 22f), Texture2D.whiteTexture);
                GUI.color = new Color(0.35f, 0.10f, 0.10f, alpha);
                GUI.DrawTexture(new Rect(cx - 2f, cy - 26f, 4f, 28f), Texture2D.whiteTexture);

                GUI.color = new Color(0.05f, 0.05f, 0.06f, alpha);
                GUI.DrawTexture(new Rect(cx + 16f, cy - 18f, 24f, 30f), Texture2D.whiteTexture);
                GUI.color = new Color(0.95f, 0.95f, 0.95f, alpha);
                GUI.DrawTexture(new Rect(cx + 20f, cy - 10f, 16f, 3f), Texture2D.whiteTexture);
            }

            // Head + Eyes + Hair
            GUI.color = new Color(skin.r, skin.g, skin.b, alpha);
            GUI.DrawTexture(new Rect(cx - 20f, cy - 62f, 40f, 36f), Texture2D.whiteTexture);
            GUI.color = new Color(0.08f, 0.08f, 0.10f, alpha);
            GUI.DrawTexture(new Rect(cx - 12f, cy - 48f, 7f, 6f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + 5f, cy - 48f, 7f, 6f), Texture2D.whiteTexture);

            GUI.color = new Color(hair.r, hair.g, hair.b, alpha);
            GUI.DrawTexture(new Rect(cx - 22f, cy - 66f, 44f, 14f), Texture2D.whiteTexture);

            GUI.matrix = prev;
        }

        private static void DrawCauseAnimation(DeathCauseType type, float vx, float vy, float bandY, float impactT, bool impacted, float elapsed, float alpha)
        {
            switch (type)
            {
                case DeathCauseType.FallingBrick:
                case DeathCauseType.FallingCrate:
                {
                    bool isBrick = type == DeathCauseType.FallingBrick;
                    float w = isBrick ? 46f : 62f;
                    float h = isBrick ? 26f : 62f;
                    float y = Mathf.Lerp(bandY - 40f, vy - 34f, impactT * impactT);
                    GUI.color = new Color(0f, 0f, 0f, alpha);
                    GUI.DrawTexture(new Rect(vx - w * 0.5f - 3f, y - 3f, w + 6f, h + 6f), Texture2D.whiteTexture);
                    GUI.color = isBrick ? new Color(0.76f, 0.24f, 0.16f, alpha) : new Color(0.68f, 0.46f, 0.22f, alpha);
                    GUI.DrawTexture(new Rect(vx - w * 0.5f, y, w, h), Texture2D.whiteTexture);
                    break;
                }

                case DeathCauseType.LightningStrike:
                {
                    if (elapsed >= 0.45f && elapsed <= 0.95f)
                    {
                        GUI.color = new Color(0.45f, 0.94f, 1f, alpha);
                        GUI.DrawTexture(new Rect(vx - 10f, bandY, 20f, (vy - bandY) * 0.6f), Texture2D.whiteTexture);
                        GUI.DrawTexture(new Rect(vx - 2f, bandY + (vy - bandY) * 0.5f, 22f, (vy - bandY) * 0.5f), Texture2D.whiteTexture);
                    }
                    break;
                }

                case DeathCauseType.HeartAttack:
                {
                    float pulse = 1f + Mathf.Sin(elapsed * 18f) * 0.18f;
                    float s = 26f * pulse;
                    GUI.color = new Color(0.95f, 0.12f, 0.18f, alpha);
                    GUI.DrawTexture(new Rect(vx - s * 0.5f, vy - 18f - s * 0.5f, s, s), Texture2D.whiteTexture);
                    break;
                }

                case DeathCauseType.PoisonCollapse:
                {
                    GUI.color = new Color(0.68f, 0.22f, 0.92f, alpha * 0.85f);
                    for (int i = 0; i < 3; i++)
                    {
                        float ox = (i - 1) * 18f;
                        float oy = ((elapsed * 45f + i * 22f) % 60f);
                        GUI.DrawTexture(new Rect(vx + ox - 7f, vy - 10f - oy, 14f, 14f), Texture2D.whiteTexture);
                    }
                    break;
                }
            }
        }

        private static Texture2D CreateSlashTexture()
        {
            const int w = 512, h = 192;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color deepRed = new Color(0.84f, 0.08f, 0.08f);
            Color creamSlash = new Color(0.99f, 0.88f, 0.84f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / w;
                    // Jagged horizontal Among Us speed-slash waves
                    float wave = Mathf.Sin(nx * 14f + ny * 3f) * 0.06f + Mathf.Sin(nx * 37f) * 0.025f;
                    bool isCream = Mathf.Abs(ny - 0.5f + wave) < 0.26f
                                   || Mathf.Abs(ny - 0.20f - wave * 0.6f) < 0.05f
                                   || Mathf.Abs(ny - 0.80f + wave * 0.6f) < 0.05f;
                    tex.SetPixel(x, y, isCream ? creamSlash : deepRed);
                }
            }
            tex.Apply();
            return tex;
        }

        private static AudioClip CreateKillStingClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.65f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                // Two dramatic low-brass / stab hits (0.0s and 0.18s)
                float hit1 = Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-t * 10f);
                float hit2 = t > 0.18f ? Mathf.Sin(2f * Mathf.PI * 82.4f * (t - 0.18f)) * Mathf.Exp(-(t - 0.18f) * 6f) : 0f;
                float slash = t < 0.12f ? (Random.value * 2f - 1f) * Mathf.Exp(-t * 25f) * 0.4f : 0f;
                data[i] = Mathf.Clamp((hit1 + hit2) * 0.65f + slash, -1f, 1f);
            }
            var clip = AudioClip.Create("AmongUsKillSting", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
