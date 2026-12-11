using TMPro;
using UnityEngine;

namespace ControllerTutorialKit.Adapters.UGUI
{
    /// <summary>
    /// How the tutorial card looks: its fonts, its colours and its size in the room.
    ///
    /// It lives in this adapter and not on the tutorial's profile because a font is a TextMesh
    /// Pro type, and the kit's runtime names no UI framework.
    ///
    /// With no asset assigned the card is built from an instance of this class made on the
    /// spot, so the field initialisers are the default look: a light card with a blue accent.
    /// A project restyles the card by making one asset and handing it to the builder.
    /// </summary>
    [CreateAssetMenu(fileName = "ControllerTutorialCardStyle",
                     menuName = "Controller Tutorial Kit/Card Style")]
    public class ControllerTutorialCardStyle : ScriptableObject
    {
        [Header("Type")]
        [Tooltip("Body copy. Left empty, TextMesh Pro's default font.")]
        public TMP_FontAsset BodyFont;

        [Tooltip("Headings and the status line. Left empty, the body font in bold.")]
        public TMP_FontAsset HeadingFont;

        [Header("Size in the room")]
        [Tooltip("Metres per canvas unit. The card is 860 units wide, so 0.0015 makes it 1.29 m.")]
        [Range(0.0005f, 0.004f)] public float CanvasScale = 0.0015f;

        [Tooltip("The canvas sorting order. World canvases are ordered by this alone, never by " +
                 "distance, so it must be above whatever the card can overlap.")]
        public int SortingOrder = 40;

        [Header("Card")]
        public Color CardGround = Color.white;
        public Color CardEdge = new Color(0.82f, 0.85f, 0.88f, 1f);

        [Tooltip("The rule across the top, the control being taught, and the current step.")]
        public Color Accent = new Color(0.11f, 0.42f, 0.84f, 1f);

        [Tooltip("A control fully pressed, and a step that is done.")]
        public Color Success = new Color(0.07f, 0.56f, 0.36f, 1f);

        [Tooltip("The status line when a controller has to be picked up.")]
        public Color Warning = new Color(0.72f, 0.42f, 0.04f, 1f);

        [Header("Text")]
        public Color TextPrimary = new Color(0.07f, 0.09f, 0.12f, 1f);
        public Color TextBody = new Color(0.24f, 0.27f, 0.31f, 1f);
        public Color TextMuted = new Color(0.42f, 0.46f, 0.50f, 1f);

        [Header("Controller drawing")]
        [Tooltip("The controller's body.")]
        public Color ControllerBody = new Color(0.86f, 0.88f, 0.90f, 1f);

        [Tooltip("A control that is not the one being taught.")]
        public Color ControlIdle = new Color(0.68f, 0.71f, 0.75f, 1f);

        [Tooltip("The empty part of the hold bar, and steps not yet reached.")]
        public Color Track = new Color(0.88f, 0.90f, 0.92f, 1f);

        [Tooltip("How faint the controller that is NOT being asked is drawn.")]
        [Range(0.1f, 1f)] public float UnaskedAlpha = 0.35f;

        [Header("Controller models on the card")]
        [Tooltip("The colour a control is given when it is pointed out: on the model itself, " +
                 "on the ring and on the line to its name.")]
        public Color ControlHighlight = new Color(0.10f, 0.47f, 1f, 1f);

        [Tooltip("Metres. Each model is scaled until its longest side is this, so every " +
                 "controller generation fills its place on the card the same.")]
        [Range(0.1f, 0.8f)] public float ModelSize = 0.25f;

        [Tooltip("Metres the models stand in front of the card, toward the viewer. Enough that " +
                 "turning one never pushes it through the card.")]
        [Range(0.05f, 0.6f)] public float ModelStandOff = 0.22f;

        [Tooltip("How the RIGHT controller is turned for the opening, in the card's own frame " +
                 "(the card's forward points away from the viewer). The left one is mirrored.")]
        public Vector3 FrontViewEuler = new Vector3(-60f, 0f, 0f);

        [Tooltip("How the RIGHT controller is turned to show its trigger and grab button from " +
                 "the side. The left one is mirrored.")]
        public Vector3 SideViewEuler = new Vector3(-60f, -90f, 0f);

        [Tooltip("The brightness of the small lamp the card holds in front of its models. The " +
                 "models are lit geometry, and a room lit only by baked lighting, with no light " +
                 "probes, leaves anything that was not baked BLACK. The lamp is short-ranged, " +
                 "so it lights the models and nothing else in the room. 0 switches it off, for " +
                 "a scene that already lights moving objects.")]
        [Range(0f, 3f)] public float DisplayLightIntensity = 0.38f;

        [Tooltip("Metres the lamp reaches. Short on purpose.")]
        [Range(0.3f, 3f)] public float DisplayLightRange = 1.2f;

        [Tooltip("Metres in front of the card the lamp hangs, toward the viewer.")]
        [Range(0.2f, 1.5f)] public float DisplayLightStandOff = 0.6f;

        [Tooltip("How much bigger the name labels on the card's models are than the ones that " +
                 "point at a controller in the hand. They are read from across the room.")]
        [Range(1f, 6f)] public float PanelCalloutScale = 2f;
    }
}
