using UnityEngine;

namespace Apradh.Campaign
{
    /// <summary>
    /// Generates 5 distinct Rome II-style procedural 32x32 diplomatic attitude face sprites
    /// (Very Friendly, Friendly, Indifferent, Unfriendly, Hostile) with unique expressions & colors.
    /// </summary>
    public static class CampaignDiplomacyFaceIcons
    {
        private const int Size = 32;
        private static readonly Sprite[] CachedSprites = new Sprite[5];

        public static Sprite GetFaceSprite(int relationScore)
        {
            return GetFaceSprite(CampaignDiplomacyManager.GetRelationTier(relationScore));
        }

        public static Sprite GetFaceSprite(CampaignRelationTier tier)
        {
            int idx = Mathf.Clamp((int)tier, 0, 4);
            if (CachedSprites[idx] != null)
            {
                return CachedSprites[idx];
            }

            Color fillColor = GetTierColor(tier);
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[Size * Size];
            Color32 darkInk = new Color32(22, 18, 16, 255);
            Color32 teethWhite = new Color32(248, 246, 238, 255);
            Color32 rimDark = new Color32(18, 15, 14, 245);
            Color32 fill32 = new Color32(
                (byte)Mathf.RoundToInt(fillColor.r * 255f),
                (byte)Mathf.RoundToInt(fillColor.g * 255f),
                (byte)Mathf.RoundToInt(fillColor.b * 255f),
                255);

            float cx = 15.5f;
            float cy = 15.5f;
            float outerR = 14.5f;
            float innerR = 12.7f;

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist > outerR)
                    {
                        pixels[y * Size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color32 px = dist >= innerR ? rimDark : fill32;
                    if (dist < innerR)
                    {
                        if (IsEyeOrBrowPixel(tier, x, y))
                        {
                            px = darkInk;
                        }
                        else
                        {
                            int mouthState = GetMouthPixelState(tier, x, y);
                            if (mouthState == 1) px = darkInk;
                            else if (mouthState == 2) px = teethWhite;
                        }
                    }

                    pixels[y * Size + x] = px;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0, 0, Size, Size),
                new Vector2(0.5f, 0.5f),
                32f);
            CachedSprites[idx] = sprite;
            return sprite;
        }

        private static Color GetTierColor(CampaignRelationTier tier)
        {
            switch (tier)
            {
                case CampaignRelationTier.VeryFriendly: return new Color(0.18f, 0.72f, 0.36f, 1f);
                case CampaignRelationTier.Friendly: return new Color(0.54f, 0.84f, 0.36f, 1f);
                case CampaignRelationTier.Indifferent: return new Color(0.92f, 0.82f, 0.34f, 1f);
                case CampaignRelationTier.Unfriendly: return new Color(0.92f, 0.52f, 0.22f, 1f);
                default: return new Color(0.88f, 0.24f, 0.20f, 1f);
            }
        }

        private static bool IsEyeOrBrowPixel(CampaignRelationTier tier, int x, int y)
        {
            float leftEyeX = 10.5f;
            float rightEyeX = 20.5f;
            float eyeY = 19.5f;

            if (tier == CampaignRelationTier.VeryFriendly)
            {
                // Happy upward-curved squint arcs (^ ^)
                float dl = Mathf.Abs(x - leftEyeX);
                float dr = Mathf.Abs(x - rightEyeX);
                if (dl <= 2.6f && Mathf.Abs(y - (20.5f - 0.24f * dl * dl)) <= 1.05f) return true;
                if (dr <= 2.6f && Mathf.Abs(y - (20.5f - 0.24f * dr * dr)) <= 1.05f) return true;
                return false;
            }

            bool inLeftEye = ((x - leftEyeX) * (x - leftEyeX) + (y - eyeY) * (y - eyeY)) <= 3.6f;
            bool inRightEye = ((x - rightEyeX) * (x - rightEyeX) + (y - eyeY) * (y - eyeY)) <= 3.6f;
            if (inLeftEye || inRightEye) return true;

            if (tier == CampaignRelationTier.Hostile)
            {
                // Sharp inward V angry brows (\ /)
                if (x >= 7 && x <= 14 && Mathf.Abs(y - (24.5f - 0.45f * (x - 7))) <= 0.95f) return true;
                if (x >= 17 && x <= 24 && Mathf.Abs(y - (21.3f + 0.45f * (x - 17))) <= 0.95f) return true;
            }
            else if (tier == CampaignRelationTier.Unfriendly)
            {
                // Mild angled brows
                if (x >= 8 && x <= 13 && Mathf.Abs(y - (23.8f - 0.22f * (x - 8))) <= 0.85f) return true;
                if (x >= 18 && x <= 23 && Mathf.Abs(y - (22.7f + 0.22f * (x - 18))) <= 0.85f) return true;
            }

            return false;
        }

        // Returns 0 = none, 1 = dark ink, 2 = white teeth
        private static int GetMouthPixelState(CampaignRelationTier tier, int x, int y)
        {
            float dx = x - 15.5f;

            switch (tier)
            {
                case CampaignRelationTier.VeryFriendly:
                    if (Mathf.Abs(dx) <= 6.5f)
                    {
                        float bottomCurve = 7.6f + 0.12f * dx * dx;
                        if (y <= 13.0f && y >= bottomCurve)
                        {
                            return y >= 11.4f && Mathf.Abs(dx) <= 4.8f ? 2 : 1;
                        }
                    }
                    return 0;

                case CampaignRelationTier.Friendly:
                    if (Mathf.Abs(dx) <= 5.5f)
                    {
                        float curve = 9.4f + 0.11f * dx * dx;
                        if (Mathf.Abs(y - curve) <= 1.0f) return 1;
                    }
                    return 0;

                case CampaignRelationTier.Indifferent:
                    if (Mathf.Abs(dx) <= 5.2f && Mathf.Abs(y - 10.5f) <= 0.95f) return 1;
                    return 0;

                case CampaignRelationTier.Unfriendly:
                    if (Mathf.Abs(dx) <= 5.2f)
                    {
                        float curve = 12.2f - 0.10f * dx * dx;
                        if (Mathf.Abs(y - curve) <= 0.95f) return 1;
                    }
                    return 0;

                default: // Hostile
                    if (Mathf.Abs(dx) <= 6.2f)
                    {
                        float curve = 12.6f - 0.13f * dx * dx;
                        if (Mathf.Abs(y - curve) <= 1.1f) return 1;
                    }
                    return 0;
            }
        }
    }
}

