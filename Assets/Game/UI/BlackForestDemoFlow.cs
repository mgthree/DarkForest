using System;
using System.Collections;
using Game.EnvironmentRendering;
using Game.Player;
using Game.Player.CapePrototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    [DefaultExecutionOrder(-180)]
    public sealed class BlackForestDemoFlow : MonoBehaviour
    {
        [Serializable]
        private struct Art
        {
            public Texture2D pixels, glow;
            public Vector2 topLeft;
        }

        private enum ScreenState { Menu, Playing, Paused, Dead, Complete, Transition }
        [Header("场景")]
        [SerializeField] private PlayerController2D player;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private BigBirdPlayerEncounter encounter;
        [SerializeField] private float menuCameraX = 19.2f;
        [SerializeField] private float exitX = 37.8f;
        [SerializeField] private string nextScene;

        [Header("正式原画")]
        [SerializeField] private Art openTitle, start, exit, exitExtra, decor;
        [SerializeField] private Art deathTitle, retry, mainMenu;

        [Header("界面与节奏")]
        [SerializeField, Range(0f, 1f)] private float backgroundBrightness = .30f;
        [SerializeField, Range(1f, 1.2f)] private float hoverScale = 1.06f;
        [SerializeField, Min(.01f)] private float hoverSeconds = .15f;
        [SerializeField, Range(0f, 1f)] private float idleGlow = .28f;
        [SerializeField, Range(0f, 1f)] private float hoverGlow = .49f;
        [SerializeField, Min(0f)] private float transitionSeconds = .4f;
        [SerializeField, Min(0f)] private float deathDarken = 1.5f;
        [SerializeField, Min(0f)] private float deathHold = .3f;
        [SerializeField, Min(0f)] private float deathReveal = .8f;

        private static bool playOnNextLoad;
        private static readonly Vector2 Reference = new Vector2(1280, 720);
        private ScreenState state;
        private RectTransform stage;
        private CanvasGroup menu, death, pause, complete;
        private Image black;
        private RawImage ornament;
        private PlayerHealth health;
        private HangingFruitInteractor fruit;
        private EnvironmentTestCamera followCamera;
        private EventSystem events;
        private Button primaryMenu, primaryDeath, primaryPause, primaryComplete;
        private int lastWidth, lastHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEntry() => playOnNextLoad = false;

        private void Awake()
        {
            bool gameplay = playOnNextLoad;
            playOnNextLoad = false;
            Time.timeScale = 1f;
            health = player.GetComponent<PlayerHealth>();
            fruit = player.GetComponent<HangingFruitInteractor>();
            followCamera = worldCamera.GetComponent<EnvironmentTestCamera>();
            CreateInterface();

            if (gameplay)
            {
                state = ScreenState.Transition;
                health.Died += BeginDeath;
                Freeze(true);
                SetBlack(1f);
                StartCoroutine(RevealGame());
            }
            else
            {
                state = ScreenState.Menu;
                player.gameObject.SetActive(false);
                followCamera.enabled = false;
                var debug = worldCamera.GetComponent<CapeTestView>();
                if (debug != null) debug.enabled = false;
                worldCamera.transform.position = new Vector3(menuCameraX, 3.6f, worldCamera.transform.position.z);
                encounter.enabled = false;
                var bird = encounter.GetComponent<BigBirdUtilityAI>();
                bird.enabled = false;
                encounter.GetComponent<VisionSensor>().enabled = false;
                encounter.GetComponent<BigBirdVisionFan>().enabled = false;
                Show(menu, primaryMenu);
            }
            FitCamera();
        }

        private void Update()
        {
            FitCamera();
            if (state == ScreenState.Menu)
                ornament.color = Color.white * (1f - .022f * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 1.25f)));

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (state == ScreenState.Playing) Pause();
                else if (state == ScreenState.Paused) Resume();
            }

            if (state == ScreenState.Playing && player.transform.position.x >= exitX)
            {
                if (!string.IsNullOrWhiteSpace(nextScene))
                    BeginReload(true, nextScene);
                else
                {
                    state = ScreenState.Complete;
                    Freeze(true);
                    Show(complete, primaryComplete);
                }
            }
        }

        private void FitCamera()
        {
            int width = Screen.width, height = Screen.height;
            if (width == lastWidth && height == lastHeight || width == 0 || height == 0) return;
            lastWidth = width;
            lastHeight = height;
            float ratio = (float)width / height;
            float target = Reference.x / Reference.y;
            Vector2 fit = ratio > target ? new Vector2(target / ratio, 1f) : new Vector2(1f, ratio / target);
            worldCamera.rect = new Rect((Vector2.one - fit) * .5f, fit);
        }

        private void Freeze(bool frozen)
        {
            player.SuspendInput(frozen);
            if (fruit != null) fruit.enabled = !frozen;
            followCamera.enabled = !frozen;
            Time.timeScale = frozen ? 0f : 1f;
        }

        private void Pause()
        {
            state = ScreenState.Paused;
            Freeze(true);
            Show(pause, primaryPause);
        }

        private void Resume()
        {
            if (state != ScreenState.Paused) return;
            Hide(pause);
            state = ScreenState.Playing;
            Freeze(false);
        }

        private void BeginDeath()
        {
            if (state != ScreenState.Playing) return;
            state = ScreenState.Dead;
            Freeze(true);
            StartCoroutine(DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            black.transform.SetAsLastSibling();
            yield return FadeBlack(1f, deathDarken);
            yield return new WaitForSecondsRealtime(deathHold);
            death.transform.SetAsLastSibling();
            death.gameObject.SetActive(true);
            for (float t = 0f; t < deathReveal; t += Time.unscaledDeltaTime)
            {
                death.alpha = t / deathReveal;
                yield return null;
            }
            Show(death, primaryDeath);
        }

        private void BeginReload(bool gameplay, string scenePath = null)
        {
            if (state == ScreenState.Transition) return;
            state = ScreenState.Transition;
            SetGroupInput(menu, false);
            SetGroupInput(death, false);
            SetGroupInput(pause, false);
            SetGroupInput(complete, false);
            events.SetSelectedGameObject(null);
            if (player.gameObject.activeSelf) Freeze(true);
            StartCoroutine(Reload(gameplay, scenePath));
        }

        private IEnumerator Reload(bool gameplay, string path)
        {
            black.transform.SetAsLastSibling();
            yield return FadeBlack(1f, transitionSeconds);
            playOnNextLoad = gameplay;
            if (string.IsNullOrEmpty(path))
                yield return SceneManager.LoadSceneAsync(gameObject.scene.buildIndex, LoadSceneMode.Single);
            else
                yield return SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
        }

        private IEnumerator RevealGame()
        {
            yield return FadeBlack(0f, transitionSeconds);
            state = ScreenState.Playing;
            Freeze(false);
        }

        private IEnumerator FadeBlack(float target, float seconds)
        {
            float from = black.color.a;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetBlack(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            SetBlack(target);
        }

        private void SetBlack(float alpha) => black.color = new Color(0f, 0f, 0f, alpha);
        private void OnDestroy()
        {
            if (health != null) health.Died -= BeginDeath;
            Time.timeScale = 1f;
        }

        private void CreateInterface()
        {
            var canvasObject = new GameObject("Demo canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            stage = Box(canvasObject.transform, "16:9 frame", Vector2.zero, Reference);
            AddBars();
            events = EventSystem.current;
            if (events == null)
            {
                var input = new GameObject("Demo event system", typeof(EventSystem), typeof(StandaloneInputModule));
                input.transform.SetParent(transform, false);
                events = input.GetComponent<EventSystem>();
            }

            menu = Panel("Opening");
            Fill(menu.transform, "Forest dimmer", new Color(0f, 0f, 0f, 1f - backgroundBrightness));
            Paint(menu.transform, "Hand-painted title", openTitle);
            primaryMenu = ArtButton(menu.transform, "Start", start, () => BeginReload(true));
            ArtButton(menu.transform, "Exit", exit, Application.Quit);
            Paint(menu.transform, "Exit layer detail", exitExtra);
            ornament = Paint(menu.transform, "Decoration", decor);

            death = Panel("Death");
            Paint(death.transform, "Hand-painted death title", deathTitle, new Color(1f, .24f, .19f));
            primaryDeath = ArtButton(death.transform, "Retry", retry, () => BeginReload(true));
            ArtButton(death.transform, "Main Menu", mainMenu, () => BeginReload(false));

            pause = Panel("Pause");
            Fill(pause.transform, "Pause backdrop", new Color(0f, 0f, 0f, .76f));
            TextAt(pause.transform, "Paused", new Vector2(640, 245), 46);
            primaryPause = TextButton(pause.transform, "Resume", 360, Resume);
            TextButton(pause.transform, "Main Menu", 438, () => BeginReload(false));

            complete = Panel("Map complete");
            Fill(complete.transform, "Complete backdrop", new Color(0f, 0f, 0f, .87f));
            TextAt(complete.transform, "Black Forest complete", new Vector2(640, 260), 44);
            primaryComplete = TextButton(complete.transform, "Main Menu", 390, () => BeginReload(false));

            black = Fill(stage, "Black transition", Color.clear);
            Hide(menu);
            Hide(death);
            Hide(pause);
            Hide(complete);
        }

        private CanvasGroup Panel(string panelName)
        {
            var panel = Box(stage, panelName, Vector2.zero, Reference).gameObject.AddComponent<CanvasGroup>();
            panel.alpha = 0f;
            SetGroupInput(panel, false);
            return panel;
        }

        private void Show(CanvasGroup group, Button first)
        {
            group.gameObject.SetActive(true);
            group.alpha = 1f;
            SetGroupInput(group, true);
            events.SetSelectedGameObject(first.gameObject);
        }

        private static void SetGroupInput(CanvasGroup group, bool enabled)
        {
            group.interactable = enabled;
            group.blocksRaycasts = enabled;
        }

        private static void Hide(CanvasGroup group)
        {
            group.alpha = 0f;
            group.gameObject.SetActive(false);
            SetGroupInput(group, false);
        }

        private Button ArtButton(Transform parent, string label, Art art, UnityEngine.Events.UnityAction action)
        {
            Vector2 size = Size(art.pixels);
            var hit = Box(parent, label, ToStage(art.topLeft + size * .5f), size);
            var visual = Box(hit, "Fixed-center artwork", Vector2.zero, size);
            var halo = MakeGlow(visual, art.glow, Color.white);
            MakeImage(visual, "Original pixels", art.pixels, Vector2.zero);
            var button = AddButton(hit, action);
            hit.gameObject.AddComponent<PaintedButtonHover>().Configure(visual, halo, hoverScale, hoverSeconds, idleGlow, hoverGlow);
            return button;
        }

        private RawImage Paint(Transform parent, string label, Art art, Color? glowTint = null)
        {
            var visual = Box(parent, label, ToStage(art.topLeft + Size(art.pixels) * .5f), Size(art.pixels));
            MakeGlow(visual, art.glow, glowTint ?? Color.white);
            return MakeImage(visual, "Original pixels", art.pixels, Vector2.zero);
        }

        private RawImage MakeGlow(Transform parent, Texture2D texture, Color tint)
        {
            if (texture == null) return null;
            var glow = MakeImage(parent, "Alpha halo", texture, Vector2.zero);
            tint.a = idleGlow;
            glow.color = tint;
            return glow;
        }

        private static RawImage MakeImage(Transform parent, string label, Texture2D texture, Vector2 position)
        {
            var graphic = Box(parent, label, position, Size(texture)).gameObject.AddComponent<RawImage>();
            graphic.texture = texture;
            graphic.raycastTarget = false;
            return graphic;
        }

        private Button TextButton(Transform parent, string label, float y, UnityEngine.Events.UnityAction action)
        {
            var hit = Box(parent, label, ToStage(new Vector2(640, y)), new Vector2(248, 56));
            var text = TextAt(hit, label, Reference * .5f, 26);
            hit.gameObject.AddComponent<PaintedButtonHover>().Configure(text.rectTransform, null, hoverScale, hoverSeconds, idleGlow, hoverGlow);
            return AddButton(hit, action);
        }

        private static Text TextAt(Transform parent, string label, Vector2 center, int size)
        {
            var text = Box(parent, label + " text", ToStage(center), new Vector2(720, 60)).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = label;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static Button AddButton(RectTransform target, UnityEngine.Events.UnityAction action)
        {
            var hitArea = target.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
            return button;
        }

        private static Image Fill(Transform parent, string label, Color color)
        {
            var image = Box(parent, label, Vector2.zero, Reference).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void AddBars()
        {
            foreach (Vector2 direction in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
            {
                Vector2 position = new Vector2(direction.x * (640 + 4096), direction.y * (360 + 4096));
                var bar = Box(stage, "Letterbox", position, Vector2.one * 8192f).gameObject.AddComponent<Image>();
                bar.color = Color.black;
                bar.raycastTarget = false;
            }
        }

        private static RectTransform Box(Transform parent, string label, Vector2 position, Vector2 size)
        {
            var box = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(parent, false);
            box.anchorMin = box.anchorMax = box.pivot = Vector2.one * .5f;
            box.sizeDelta = size;
            box.anchoredPosition = position;
            return box;
        }

        private static Vector2 ToStage(Vector2 canvasPoint) => new Vector2(canvasPoint.x - 640f, 360f - canvasPoint.y);
        private static Vector2 Size(Texture2D texture) => new Vector2(texture.width, texture.height);
    }
}
