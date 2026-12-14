using UnityEngine;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>Demo HUD (IMGUI, no UI package needed): health bar, damage flash, hit direction, ammo, crosshair, respawn timer.</summary>
    public partial class DemoPlayer
    {
        const float FlashSeconds = 0.4f, IndicatorSeconds = 1.2f, LowHealth = 0.3f;
        static readonly Color Back = new Color(0f, 0f, 0f, 0.55f), Trail = new Color(1f, 0.85f, 0.4f, 0.9f);

        float shownHealth01 = 1f, lastHitTime = -10f, diedTime;
        Vector3 lastHitFrom;
        GUIStyle text, bigText;
        float styleScale;

        void OnHudDamaged(DamageInfo info)
        {
            lastHitTime = Time.time;
            if (audioSource != null && hurtClip != null) audioSource.PlayOneShot(hurtClip, 0.7f);
            lastHitFrom = -info.Direction; // from us back toward whatever hit us
            if (health.IsDead) diedTime = Time.time;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return; // draw once per frame
            float s = Screen.height / 1080f;
            Styles(s);
            float w = Screen.width, h = Screen.height, cx = w * 0.5f, cy = h * 0.5f;
            float health01 = health.Current / health.Max;
            shownHealth01 = health01 > shownHealth01 ? health01 : Mathf.MoveTowards(shownHealth01, health01, Time.unscaledDeltaTime * 0.4f);

            // red flash on hit, slow pulse when low
            float sinceHit = Time.time - lastHitTime;
            float red = Mathf.Clamp01(1f - sinceHit / FlashSeconds) * 0.35f;
            if (!health.IsDead && health01 < LowHealth) red = Mathf.Max(red, 0.1f + 0.06f * Mathf.Sin(Time.time * 6f));
            if (red > 0f) Fill(new Rect(0f, 0f, w, h), new Color(0.75f, 0f, 0f, red));

            if (health.IsDead)
            {
                Shadowed(new Rect(0f, cy - 70f * s, w, 70f * s), "YOU DIED", bigText);
                Shadowed(new Rect(0f, cy, w, 40f * s), $"Respawning in {Mathf.Max(0f, diedTime + respawnDelay - Time.time):0.0}s", text);
                return;
            }

            // crosshair
            float gap = 6f * s, len = 10f * s, t = 2f * s;
            Color white = new Color(1f, 1f, 1f, 0.9f);
            Fill(new Rect(cx - gap - len, cy - t * 0.5f, len, t), white);
            Fill(new Rect(cx + gap, cy - t * 0.5f, len, t), white);
            Fill(new Rect(cx - t * 0.5f, cy - gap - len, t, len), white);
            Fill(new Rect(cx - t * 0.5f, cy + gap, t, len), white);

            // where the last hit came from: 0 deg = ahead
            if (sinceHit < IndicatorSeconds && cameraPivot != null)
            {
                Vector3 fwd = cameraPivot.forward, from = lastHitFrom;
                fwd.y = 0f;
                from.y = 0f;
                if (fwd.sqrMagnitude > 1e-4f && from.sqrMagnitude > 1e-4f)
                {
                    var saved = GUI.matrix;
                    GUIUtility.RotateAroundPivot(Vector3.SignedAngle(fwd, from, Vector3.up), new Vector2(cx, cy));
                    Fill(new Rect(cx - 40f * s, cy - 150f * s, 80f * s, 10f * s), new Color(1f, 0.15f, 0.1f, 1f - sinceHit / IndicatorSeconds));
                    GUI.matrix = saved;
                }
            }

            // health bar, bottom left
            var bar = new Rect(40f * s, h - 76f * s, 380f * s, 26f * s);
            Fill(new Rect(bar.x - 4f * s, bar.y - 4f * s, bar.width + 8f * s, bar.height + 8f * s), Back);
            Fill(new Rect(bar.x, bar.y, bar.width * shownHealth01, bar.height), Trail);
            Fill(new Rect(bar.x, bar.y, bar.width * health01, bar.height), Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.25f, 0.85f, 0.3f), health01));
            text.alignment = TextAnchor.MiddleLeft;
            Shadowed(new Rect(bar.x + 10f * s, bar.y, bar.width, bar.height), $"HP  {health.Current:0} / {health.Max:0}", text);

            // ammo, bottom right
            if (weapon != null)
            {
                bigText.alignment = TextAnchor.LowerRight;
                text.alignment = TextAnchor.LowerRight;
                var ammoRect = new Rect(w - 340f * s, h - 110f * s, 300f * s, 70f * s);
                if (weapon.IsReloading) Shadowed(ammoRect, "RELOADING", text);
                else Shadowed(ammoRect, $"{weapon.Ammo} / {weapon.MagSize}", bigText);
                bigText.alignment = TextAnchor.MiddleCenter;
            }
            text.alignment = TextAnchor.MiddleCenter;
        }

        void Styles(float s)
        {
            if (text != null && Mathf.Approximately(s, styleScale)) return;
            styleScale = s;
            text = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(24f * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bigText = new GUIStyle(text) { fontSize = Mathf.RoundToInt(48f * s) };
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Shadowed(Rect r, string label, GUIStyle style)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), label, style);
            style.normal.textColor = Color.white;
            GUI.Label(r, label, style);
            style.normal.textColor = old;
        }
    }
}
