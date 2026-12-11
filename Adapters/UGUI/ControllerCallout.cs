using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// Makes one UI graphic ignore depth, so it is drawn over whatever is in front of it.
    ///
    /// The UI's shaders (and TextMesh Pro's) take their depth test from a material property.
    /// This gives the graphic a private copy of its material with that property set to Always.
    /// A copy, never the shared material: changing that would put every panel in the project
    /// on top of everything.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class DrawOnTop : MonoBehaviour, IMaterialModifier
    {
        private static readonly int DepthTest = Shader.PropertyToID("unity_GUIZTestMode");

        private Material _source;
        private Material _copy;

        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (baseMaterial == null || !baseMaterial.HasProperty(DepthTest)) return baseMaterial;

            if (_copy == null || _source != baseMaterial)
            {
                Release();

                _source = baseMaterial;
                _copy = new Material(baseMaterial)
                {
                    name = baseMaterial.name + " (on top)",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _copy.SetInt(DepthTest, (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            return _copy;
        }

        private void OnDestroy() => Release();

        private void Release()
        {
            if (_copy == null) return;

            if (Application.isPlaying) Destroy(_copy);
            else DestroyImmediate(_copy);

            _copy = null;
        }
    }

    /// <summary>
    /// The label that points at a real button on the controller in the wearer's hand: a ring on
    /// the button, a line leading away from it, and a short pill of text at the end of the line.
    ///
    /// It is one small world-space canvas that sits ON the button and turns to face the viewer
    /// every frame, so the ring, the line and the words stay in one plane and readable from
    /// wherever the wearer holds the controller.
    ///
    /// <b>IT IS DRAWN WITH UI IMAGES, LINE INCLUDED.</b> A line renderer would need a material,
    /// and a material means a shader found by name, which is the kind of thing that works in the
    /// editor and is missing from a headset build. The UI's own shader is always there and
    /// already draws correctly to both eyes.
    ///
    /// <b>⚠ IT DRAWS ON TOP OF EVERYTHING.</b> A world canvas is depth-tested like any other
    /// geometry, a button's pivot is inside the controller's shell, and the trigger is on the
    /// far side of the controller from the eyes. A ring that respected depth would be hidden
    /// exactly where it is needed. Every graphic here carries <see cref="DrawOnTop"/>, which
    /// hands the UI a copy of its material with the depth test switched off.
    /// It also stands a little toward the viewer, so the ring reads as ON the controller.
    ///
    /// The label goes OUTWARD: to the left of the left controller, to the right of the right
    /// one, so two callouts never cross between the hands.
    ///
    /// Built in code when first needed, and never saved into a scene.
    /// </summary>
    internal sealed class ControllerCallout
    {
        // Canvas units are half-millimetres: fine enough for text read at arm's length.
        private const float MetresPerUnit = 0.0005f;

        private const float RingSize = 64f;
        private const float OffsetX = 230f;
        private const float OffsetY = 150f;
        private const float LeaderWidth = 4f;
        private const float PillHeight = 58f;
        private const float PillPadding = 22f;
        private const float FontSize = 30f;
        private const float TowardViewer = 0.03f;

        private readonly GameObject _root;
        private readonly float _scale;
        private readonly Image _glow;
        private readonly Image _leaderImage;
        private readonly Image _ring;
        private readonly RectTransform _pill;
        private readonly TMP_Text _label;
        private readonly float _side;
        private string _shown;

        /// <param name="side">-1 puts the label to the viewer's left, +1 to their right.</param>
        /// <param name="scale">1 is sized for a controller held at arm's length. Larger for a
        /// model read from across a room.</param>
        public ControllerCallout(string name, float side, ControllerTutorialCardStyle style, int layer,
                                 float scale = 1f, Color? lineColor = null,
                                 HideFlags flags = HideFlags.None, float ringSize = RingSize,
                                 Vector2? labelOffset = null, GameObject owner = null)
        {
            Vector2 reach = labelOffset ?? new Vector2(OffsetX, OffsetY);
            _side = side < 0f ? -1f : 1f;
            _scale = Mathf.Max(0.1f, scale);

            _root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _root.layer = layer;
            _root.hideFlags = flags;

            // Beside the card, not in whichever scene happens to be active: see TutorialSceneHome.
            TutorialSceneHome.Adopt(_root, owner);

            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = style.SortingOrder + 1;

            var scaler = _root.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 6f;

            var rect = (RectTransform)_root.transform;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one * (MetresPerUnit * _scale);

            var offset = new Vector2(_side * reach.x, reach.y);
            Vector2 direction = offset.normalized;

            // ── The line, from the ring's rim to the pill ───────────────────────
            // ── A soft disc under the ring, so the spot reads as lit ────────────
            _glow = NewImage("Glow", rect, style.Accent, layer);
            _glow.sprite = ControllerDiagramPainter.Disc;
            _glow.rectTransform.sizeDelta = new Vector2(ringSize * 0.78f, ringSize * 0.78f);

            Image leader = NewImage("Leader", rect, lineColor ?? style.Accent, layer);
            _leaderImage = leader;
            RectTransform leaderRT = leader.rectTransform;
            leaderRT.pivot = new Vector2(0f, 0.5f);
            leaderRT.anchoredPosition = direction * (ringSize * 0.5f);
            leaderRT.sizeDelta = new Vector2(offset.magnitude - ringSize * 0.5f, LeaderWidth);
            leaderRT.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

            // ── The ring, on the button ─────────────────────────────────────────
            _ring = NewImage("Ring", rect, style.Accent, layer);
            _ring.sprite = ControllerDiagramPainter.Ring;
            _ring.rectTransform.sizeDelta = new Vector2(ringSize, ringSize);

            // ── The pill, growing outward from the end of the line ──────────────
            Image pill = NewImage("Label", rect, style.CardGround, layer);
            pill.sprite = ControllerDiagramPainter.RoundedRect;
            pill.type = Image.Type.Sliced;
            _pill = pill.rectTransform;
            _pill.pivot = new Vector2(_side < 0f ? 1f : 0f, 0.5f);
            _pill.anchoredPosition = offset;

            var textGO = new GameObject("Text", typeof(RectTransform));
            textGO.layer = layer;
            textGO.transform.SetParent(_pill, false);

            _label = textGO.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = style.HeadingFont != null ? style.HeadingFont
                               : style.BodyFont != null ? style.BodyFont
                               : TMP_Settings.defaultFontAsset;
            if (font != null) _label.font = font;
            _label.fontStyle = style.HeadingFont != null ? FontStyles.Normal : FontStyles.Bold;
            _label.fontSize = FontSize;
            _label.color = style.TextPrimary;
            _label.alignment = TextAlignmentOptions.Center;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.raycastTarget = false;

            RectTransform textRT = _label.rectTransform;
            textRT.anchorMin = Vector2.zero;
            textRT.anchorMax = Vector2.one;
            textRT.offsetMin = textRT.offsetMax = Vector2.zero;

            foreach (Graphic graphic in _root.GetComponentsInChildren<Graphic>(true))
            {
                graphic.gameObject.AddComponent<DrawOnTop>();
                graphic.SetMaterialDirty();
            }

            if (flags != HideFlags.None)
                foreach (Transform t in _root.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = flags;

            _root.SetActive(false);
        }

        /// <summary>Stand on <paramref name="anchor"/>, facing <paramref name="viewer"/>.</summary>
        public void Draw(Transform anchor, Transform viewer, string text, Color ringColor)
        {
            if (anchor != null) Draw(anchor.position, viewer, text, ringColor);
        }

        /// <summary>Stand on a point in the room, facing <paramref name="viewer"/>.</summary>
        public void Draw(Vector3 point, Transform viewer, string text, Color ringColor)
        {
            if (_root == null) return;

            if (!ReferenceEquals(text, _shown))
            {
                _shown = text;
                _label.text = text ?? string.Empty;

                float width = _label.GetPreferredValues(_label.text).x + PillPadding * 2f;
                _pill.sizeDelta = new Vector2(width, PillHeight);
            }

            _ring.color = ringColor;
            _leaderImage.color = ringColor;
            _glow.color = new Color(ringColor.r, ringColor.g, ringColor.b, 0.35f);

            Vector3 position = point;
            Quaternion rotation = Quaternion.identity;

            if (viewer != null)
            {
                Vector3 away = position - viewer.position;
                if (away.sqrMagnitude > 1e-6f)
                {
                    away.Normalize();
                    position -= away * (TowardViewer * _scale);

                    // A canvas is read from behind its forward axis.
                    rotation = Quaternion.LookRotation(away, Vector3.up);
                }
            }

            _root.transform.SetPositionAndRotation(position, rotation);
            if (!_root.activeSelf) _root.SetActive(true);
        }

        public void Hide()
        {
            if (_root != null && _root.activeSelf) _root.SetActive(false);
        }

        public void Destroy()
        {
            if (_root == null) return;

            if (Application.isPlaying) Object.Destroy(_root);
            else Object.DestroyImmediate(_root);
        }

        private static Image NewImage(string name, RectTransform parent, Color color, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = layer;
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;

            RectTransform rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return image;
        }
    }
}
