using System;
using UnityEngine;
using UnityEngine.UI;

namespace Eldoria.PlayerClarity
{
    /// <summary>
    /// First-player-entry view prepared for the authoritative PlayerState
    /// integration. It MUST be shown before the narrator by the real scene
    /// coordinator, never enabled by a second save/PlayerPrefs flag.
    /// A successful callback is responsible for persisting and rereading
    /// the name in the canonical gateway before the view can close.
    /// </summary>
    public sealed class RoyalPlayerNamePrompt : MonoBehaviour
    {
        private RectTransform panel;
        private InputField editor;
        private Text title, question, error, confirmLabel, placeholder;
        private Button confirm;
        private RawImage ceremonyBackdrop;
        private Func<string, bool> persist;
        private bool english;
        private bool ready;

        public bool IsOpen => gameObject.activeInHierarchy && ready;

        public static RoyalPlayerNamePrompt Create(RectTransform canvasRoot) => Create(canvasRoot, false);

        public static RoyalPlayerNamePrompt Create(RectTransform canvasRoot, bool deferConstruction)
        {
            if (!canvasRoot) throw new ArgumentNullException(nameof(canvasRoot));
            var obj = new GameObject("Eldoria / first entry name parchment",
                typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(canvasRoot, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var view = obj.AddComponent<RoyalPlayerNamePrompt>();
            if (!deferConstruction) view.Construct();
            obj.SetActive(false);
            return view;
        }

        private const string CoronaArt = "ValoriaModular25D/UI/CoronaBrecha/";

        private static T Art<T>(string path) where T : UnityEngine.Object
        {
            var asset = Resources.Load<T>(path);
            if (!asset) throw new InvalidOperationException("Missing naming ceremony art: " + path);
            return asset;
        }

        private static Text Label(Transform parent, string name,
            Vector2 min, Vector2 max, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = min; r.anchorMax = max;
            r.offsetMin = r.offsetMax = Vector2.zero;
            var label = go.GetComponent<Text>();
            label.font = Art<Font>("VigiliaArt/Fonts/" + (name == "Opening question"
                ? "CormorantGaramond-SemiBold" : "SourceSans3-Semibold"));
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(12, size);
            label.resizeTextMaxSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.supportRichText = false;
            return label;
        }

        private static Image Plate(Transform parent, string name,
            Vector2 min, Vector2 max, Color fill, Color edge)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = min; r.anchorMax = max;
            r.offsetMin = r.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = fill;
            image.raycastTarget = false;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = edge;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;
            return image;
        }

        private void Construct()
        {
            if (ready) return;
            var darkness = GetComponent<Image>();
            darkness.color = new Color(.015f, .022f, .025f, .83f);
            darkness.raycastTarget = true;

            var backdrop = new GameObject("Valoria at the naming ceremony",
                typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            backdrop.transform.SetParent(transform, false);
            ceremonyBackdrop = backdrop.GetComponent<RawImage>();
            ceremonyBackdrop.color = new Color(.62f, .66f, .66f);
            ceremonyBackdrop.raycastTarget = false;
            var fit = backdrop.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

            panel = (RectTransform)new GameObject("Aged parchment", typeof(RectTransform)).transform;
            panel.SetParent(transform, false);
            panel.anchorMin = new Vector2(.07f, .13f);
            panel.anchorMax = new Vector2(.93f, .74f);
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            var inner = Plate(panel, "Inner vellum", new Vector2(.017f, .023f),
                new Vector2(.983f, .977f), Color.white, new Color(.41f, .27f, .15f, .68f));
            inner.sprite = Art<Sprite>(CoronaArt + "activity_panel_wide");
            inner.type = Image.Type.Sliced;
            Plate(panel, "Thin golden divider", new Vector2(.14f, .78f),
                new Vector2(.86f, .783f),
                new Color(.56f, .35f, .17f, .67f), Color.clear);

            title = Label(panel, "Opening question", new Vector2(.08f, .79f),
                new Vector2(.92f, .95f), 34, new Color32(245, 213, 156, 255));
            question = Label(panel, "Valoria's challenge",
                new Vector2(.11f, .48f), new Vector2(.89f, .77f), 24,
                new Color32(248, 238, 220, 255));

            var inputBack = Plate(panel, "Player's chosen name",
                new Vector2(.16f, .29f), new Vector2(.84f, .44f),
                new Color(.80f, .79f, .86f, .92f),
                new Color(.59f, .51f, .35f, .86f));
            inputBack.sprite = Art<Sprite>(CoronaArt + "wallet_inset");
            inputBack.type = inputBack.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            inputBack.raycastTarget = true;
            editor = inputBack.gameObject.AddComponent<InputField>();
            editor.characterLimit = PlayerNameRules.MaximumLength;
            editor.lineType = InputField.LineType.SingleLine;
            editor.contentType = InputField.ContentType.Standard;
            editor.textComponent = Label(inputBack.transform, "Live input",
                new Vector2(.04f, 0), new Vector2(.96f, 1), 25,
                new Color32(248, 238, 220, 255));
            editor.textComponent.alignment = TextAnchor.MiddleCenter;
            editor.textComponent.resizeTextForBestFit = false;
            placeholder = Label(inputBack.transform, "Placeholder",
                new Vector2(.04f, 0), new Vector2(.96f, 1), 22,
                new Color(.81f, .78f, .69f));
            placeholder.alignment = TextAnchor.MiddleCenter;
            editor.placeholder = placeholder;
            // A keyboard Done / loss of focus must not finalize an
            // irreversible one-time nickname. Only the explicit confirmation
            // button commits it to the canonical gateway.

            error = Label(panel, "Validation",
                new Vector2(.08f, .175f), new Vector2(.92f, .29f), 15,
                new Color32(248, 238, 220, 255));

            var actionImage = Plate(panel, "Confirm your name",
                new Vector2(.22f, .055f), new Vector2(.78f, .19f),
                Color.white,
                new Color(.91f, .72f, .40f, 1f));
            actionImage.sprite = Art<Sprite>(CoronaArt + "action_arcane");
            actionImage.raycastTarget = true;
            confirm = actionImage.gameObject.AddComponent<Button>();
            confirm.targetGraphic = actionImage;
            var colors = confirm.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(250, 239, 213, 255);
            colors.selectedColor = new Color(.90f, .96f, .93f);
            colors.pressedColor = new Color(.74f, .82f, .77f, 1f);
            colors.disabledColor = new Color(.55f, .57f, .56f, .7f);
            colors.fadeDuration = .09f;
            confirm.colors = colors;
            confirm.onClick.AddListener(Confirm);
            confirmLabel = Label(actionImage.transform, "Continue",
                new Vector2(.02f, .02f), new Vector2(.98f, .98f), 21,
                new Color32(248, 238, 220, 255));
            ready = true;
        }

        public void Open(bool inEnglish, Func<string, bool> persistToPlayerState)
        {
            if (!ready) Construct();
            if (persistToPlayerState == null)
                throw new ArgumentNullException(nameof(persistToPlayerState));
            var scene = Art<Texture2D>("DailyTreasureCeremonies/bastion_stage");
            ceremonyBackdrop.texture = scene;
            ceremonyBackdrop.GetComponent<AspectRatioFitter>().aspectRatio = scene.width / (float)scene.height;
            persist = persistToPlayerState;
            english = inEnglish;
            title.text = english ? "WHO ARE YOU?" : "¿QUIÉN ERES?";
            question.text = english
                ? "Have you come to finish off what little remains... or to help us save it?"
                : "¿Vienes a terminar con lo poco que queda… o a ayudarnos a salvarlo?";
            placeholder.text = english ? "Your name" : "Tu nombre";
            confirmLabel.text = english ? "CONTINUE" : "CONTINUAR";
            editor.text = "";
            error.text = "";
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            editor.ActivateInputField();
        }

        private void OnDisable()
        {
            if (ceremonyBackdrop) ceremonyBackdrop.texture = null;
        }

        public void Confirm()
        {
            if (!IsOpen || persist == null) return;
            if (!PlayerNameRules.TryNormalize(editor.text, out var name, out var reason))
            {
                error.text = english ? "Use 3–18 letters/numbers, spaces, - or _." : reason;
                return;
            }

            // The actual gateway callback must commit and verify the same
            // PlayerState name. Failed/stale writes leave the screen open.
            if (!persist(name))
            {
                error.text = english
                    ? "The name could not be saved. Please try again."
                    : "No se ha podido guardar el nombre. Inténtalo de nuevo.";
                return;
            }
            persist = null;
            ceremonyBackdrop.texture = null;
            gameObject.SetActive(false);
        }
    }
}
