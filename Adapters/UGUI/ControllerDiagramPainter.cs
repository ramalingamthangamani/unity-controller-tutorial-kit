using UnityEngine;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// Draws the card's pictures in code: a hand controller seen from the side, one separate
    /// shape per control so each can be lit on its own, and the two plain shapes the card is
    /// built from (a rounded panel and a dot).
    ///
    /// <b>WHY IT IS DRAWN AND NOT IMPORTED.</b> The kit has to arrive in another project as a
    /// folder of scripts and work. A texture is an asset with import settings, and a picture of
    /// one vendor's controller is somebody's artwork. A few capsules need neither, and they say
    /// the only thing the wearer needs: the trigger is under the index finger, at the front;
    /// the grab button is under the middle finger, on the handle.
    ///
    /// Every shape is a signed distance, so the edges are antialiased at any size and the
    /// drawing is a handful of numbers rather than a bitmap. The controller faces RIGHT (its
    /// trigger is on the right); the card mirrors it for the left hand.
    ///
    /// Nothing made here is saved. The sprites are created on first use, flagged
    /// <c>HideAndDontSave</c>, and made again after a domain reload.
    /// </summary>
    public static class ControllerDiagramPainter
    {
        /// <summary>The controller drawing's size in pixels. Two wide by three tall.</summary>
        public const int Width = 256;
        public const int Height = 384;

        // The moat of card colour left around each control, so a control reads as a separate
        // part even when it is the same colour as the body.
        private const float Moat = 3.5f;

        private const int CornerRadius = 48;
        private const int DiscSize = 64;

        private static Sprite _body;
        private static readonly Sprite[] Controls = new Sprite[TutorialControls.Count];
        private static Sprite _rounded;
        private static Sprite _disc;
        private static Sprite _ring;

        /// <summary>The controller's body, with a moat cut round every control.</summary>
        public static Sprite Body
        {
            get
            {
                if (_body == null) _body = MakeSprite(PaintBody(), 100f, Vector4.zero);
                return _body;
            }
        }

        /// <summary>One control's shape, the same size as <see cref="Body"/> so the two overlay
        /// exactly.</summary>
        public static Sprite Control(TutorialControl control)
        {
            int i = (int)control;
            if (i < 0 || i >= Controls.Length) return null;

            if (Controls[i] == null) Controls[i] = MakeSprite(PaintControl(control), 100f, Vector4.zero);
            return Controls[i];
        }

        /// <summary>A rounded rectangle, nine-sliced. Its corner is 24 canvas units.</summary>
        public static Sprite RoundedRect
        {
            get
            {
                if (_rounded == null)
                {
                    float b = CornerRadius;
                    _rounded = MakeSprite(PaintRounded(), 200f, new Vector4(b, b, b, b));
                }

                return _rounded;
            }
        }

        /// <summary>A circle's outline, for marking a point without covering it.</summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring == null) _ring = MakeSprite(PaintRing(), 100f, Vector4.zero);
                return _ring;
            }
        }

        /// <summary>A filled circle.</summary>
        public static Sprite Disc
        {
            get
            {
                if (_disc == null) _disc = MakeSprite(PaintDisc(), 100f, Vector4.zero);
                return _disc;
            }
        }

        /// <summary>
        /// Destroy every sprite and texture drawn so far. They are made again on next use.
        ///
        /// The drawings are held in statics, which a script reload clears, while the objects
        /// themselves are flagged to outlive everything. Without this, each recompile in the
        /// editor would leave one more set of textures behind with nothing pointing at it.
        /// </summary>
        public static void Release()
        {
            Release(ref _body);
            Release(ref _rounded);
            Release(ref _disc);
            Release(ref _ring);
            for (int i = 0; i < Controls.Length; i++) Release(ref Controls[i]);
        }

        private static void Release(ref Sprite sprite)
        {
            if (sprite == null) return;

            Texture2D texture = sprite.texture;

            if (Application.isPlaying)
            {
                Object.Destroy(sprite);
                if (texture != null) Object.Destroy(texture);
            }
            else
            {
                Object.DestroyImmediate(sprite);
                if (texture != null) Object.DestroyImmediate(texture);
            }

            sprite = null;
        }

        // ── The shapes, as signed distances in pixels (y up) ────────────────────

        /// <summary>Distance to the controller's body: a handle and a head.</summary>
        public static float BodyDistance(Vector2 p)
        {
            float handle = Capsule(p, new Vector2(112f, 70f), new Vector2(128f, 215f), 40f);
            float head = Vector2.Distance(p, new Vector2(132f, 262f)) - 66f;
            return Mathf.Min(handle, head);
        }

        /// <summary>Distance to one control's shape.</summary>
        public static float ControlDistance(TutorialControl control, Vector2 p)
        {
            switch (control)
            {
                // At the front, under the head: where the index finger rests.
                case TutorialControl.IndexTrigger:
                    return Capsule(p, new Vector2(196f, 232f), new Vector2(206f, 188f), 22f);

                // On the handle, below the trigger: where the middle finger rests.
                case TutorialControl.Grip:
                    return Capsule(p, new Vector2(170f, 150f), new Vector2(164f, 100f), 17f);

                // A cap on a short stalk, on top of the head.
                case TutorialControl.Thumbstick:
                    return Mathf.Min(
                        Capsule(p, new Vector2(88f, 346f), new Vector2(124f, 346f), 9f),
                        Capsule(p, new Vector2(106f, 326f), new Vector2(106f, 344f), 8f));

                case TutorialControl.PrimaryButton:
                    return Capsule(p, new Vector2(146f, 333f), new Vector2(162f, 330f), 8f);

                case TutorialControl.SecondaryButton:
                    return Capsule(p, new Vector2(174f, 318f), new Vector2(186f, 309f), 8f);

                default:
                    return float.MaxValue;
            }
        }

        /// <summary>Distance to whichever control is nearest.</summary>
        public static float NearestControlDistance(Vector2 p)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < TutorialControls.Count; i++)
                nearest = Mathf.Min(nearest, ControlDistance((TutorialControl)i, p));

            return nearest;
        }

        // ── Painting ────────────────────────────────────────────────────────────

        /// <summary>The body's coverage, 0 to 1 per pixel, row by row from the bottom.</summary>
        public static float[] BodyCoverage()
        {
            var coverage = new float[Width * Height];

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float body = Coverage(BodyDistance(p));
                    float moat = Coverage(NearestControlDistance(p) - Moat);
                    coverage[y * Width + x] = body * (1f - moat);
                }
            }

            return coverage;
        }

        /// <summary>One control's coverage, 0 to 1 per pixel.</summary>
        public static float[] ControlCoverage(TutorialControl control)
        {
            var coverage = new float[Width * Height];

            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    coverage[y * Width + x] =
                        Coverage(ControlDistance(control, new Vector2(x + 0.5f, y + 0.5f)));

            return coverage;
        }

        private static Texture2D PaintBody() => ToTexture(BodyCoverage(), Width, Height, true);

        private static Texture2D PaintControl(TutorialControl control)
            => ToTexture(ControlCoverage(control), Width, Height, true);

        private static Texture2D PaintRounded()
        {
            int size = CornerRadius * 2 + 2;
            float half = size * 0.5f;
            var coverage = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // A rounded box whose straight edges are one pixel long: all corner.
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - CornerRadius), 0f);
                    float qy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - CornerRadius), 0f);
                    coverage[y * size + x] = Coverage(Mathf.Sqrt(qx * qx + qy * qy) - CornerRadius);
                }
            }

            return ToTexture(coverage, size, size, false);
        }

        private static Texture2D PaintDisc()
        {
            float half = DiscSize * 0.5f;
            var coverage = new float[DiscSize * DiscSize];

            for (int y = 0; y < DiscSize; y++)
                for (int x = 0; x < DiscSize; x++)
                    coverage[y * DiscSize + x] = Coverage(
                        Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) -
                        (half - 1f));

            return ToTexture(coverage, DiscSize, DiscSize, true);
        }

        private static Texture2D PaintRing()
        {
            const int size = 128;
            const float thickness = 11f;

            float half = size * 0.5f;
            float middle = half - 1f - thickness * 0.5f;
            var coverage = new float[size * size];

            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    coverage[y * size + x] = Coverage(Mathf.Abs(
                        Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) -
                        middle) - thickness * 0.5f);

            return ToTexture(coverage, size, size, true);
        }

        // One pixel of antialiasing across the edge.
        private static float Coverage(float distance) => Mathf.Clamp01(0.5f - distance);

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - radius;
        }

        private static Texture2D ToTexture(float[] coverage, int width, int height, bool mipmaps)
        {
            var pixels = new Color32[coverage.Length];
            for (int i = 0; i < coverage.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage[i] * 255f));

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps)
            {
                name = "ControllerTutorialKit (drawn)",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            texture.SetPixels32(pixels);
            texture.Apply(mipmaps, true);
            return texture;
        }

        private static Sprite MakeSprite(Texture2D texture, float pixelsPerUnit, Vector4 border)
        {
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                          new Vector2(0.5f, 0.5f), pixelsPerUnit, 0,
                                          SpriteMeshType.FullRect, border);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
