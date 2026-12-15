using System;
using UnityEngine;

namespace BatangMaeul.Village
{
    public partial class VillageStrip
    {
        // KST minutes at which the 15-minute transition into each palette finishes.
        static readonly int[] skyMinutes = { 360, 540, 1020, 1200 };
        // Columns are upper sky, horizon, pines and snow-lit ridge. Night uses the original sprite.
        static readonly Color32[,] skyColors = {
            { new Color32(151,153,204,255), new Color32(255,207,189,255), new Color32(132,131,173,255), new Color32(244,225,226,255) },
            { new Color32(104,177,224,255), new Color32(215,238,244,255), new Color32(100,151,172,255), new Color32(237,249,251,255) },
            { new Color32(117,104,173,255), new Color32(255,173,119,255), new Color32(121,104,145,255), new Color32(245,190,162,255) }
        };
        static readonly string[] skyProperties = { "_SkyTop", "_Horizon", "_Pines", "_Snow" };
        Material skyMaterial;
        int lastSkyMinute = -1;
        float nextSkyCheck;

        void SetSkyRenderer(SpriteRenderer renderer)
        {
            if (skyMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("VillageSky");
                if (shader == null || !shader.isSupported) return;
                skyMaterial = new Material(shader);
                lastSkyMinute = -1;
            }
            renderer.sharedMaterial = skyMaterial;
            UpdateSky();
        }

        void UpdateSky()
        {
            if (skyMaterial == null || Time.unscaledTime < nextSkyCheck) return;
            nextSkyCheck = Time.unscaledTime + 1f;
            DateTime utc = Team is ServerTeamLink online ? online.SkyUtcNow : DateTime.UtcNow;
            ApplySkyMinute((utc.Hour * 60 + utc.Minute + 540) % 1440);
        }

        void ApplySkyMinute(int minute)
        {
            if (minute == lastSkyMinute) return;
            lastSkyMinute = minute;
            int next = 0;
            while (next < skyMinutes.Length && skyMinutes[next] <= minute) next++;
            next %= skyMinutes.Length;
            int current = (next + 3) % 4;
            int until = (skyMinutes[next] - minute + 1440) % 1440;
            float mix = Mathf.Clamp01(1f - until / 15f);
            float night = Mathf.Lerp(current == 3 ? 1f : 0f, next == 3 ? 1f : 0f, mix);
            skyMaterial.SetFloat("_Night", night);
            if (night >= 1f) return;
            for (int i = 0; i < skyProperties.Length; i++)
            {
                Color from = skyColors[current == 3 ? next : current, i];
                Color to = skyColors[next == 3 ? current : next, i];
                skyMaterial.SetVector(skyProperties[i], Color.Lerp(from, to, mix));
            }
        }
    }
}
