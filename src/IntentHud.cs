using System;
using System.Collections.Generic;
using Battle;
using Battle.Enemies;
using Battle.StatusEffects;
using PeglinEnemyIntents.Core;
using PeglinUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// Shows every enemy's next move over its head during the player's turn, a tooltip on hover, and the incoming
    /// damage over Peglin. Predictions refresh several times a second, so killing or stunning an enemy mid-shot updates
    /// what the ones behind it will do.
    /// </summary>
    internal sealed class IntentHud : MonoBehaviour
    {
        private const float RefreshSeconds = 0.15f;
        private const float GapAboveEnemy = 10f;
        private const float GapAbovePeglin = 32f; // clear of the head, leaving room for things drawn just above the character
        private const float ScreenMargin = 8f;
        private const float GapBesideBar = 10f;

        private static IntentHud _instance;

        private readonly GameReader _reader = new GameReader();
        private readonly Dictionary<int, IntentView> _views = new Dictionary<int, IntentView>();
        private readonly Dictionary<int, Intent> _intents = new Dictionary<int, Intent>();
        private readonly List<int> _gone = new List<int>();
        private OrbIcons _icons;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private IntentTooltip _tooltip;
        private IncomingBadge _badge;
        private TMP_FontAsset _font;
        private EnemyManager _manager;
        private BattleController _battle;
        private float _nextSearch;
        private float _nextRefresh;
        private float _errorUntil;
        private float _nextCanvasSync;
        private float _nextFontSearch;
        private bool _loggedCanvas;
        private readonly GameTooltip _gameTooltip = new GameTooltip();
        private readonly Dictionary<Transform, List<Graphic>> _uiParts = new Dictionary<Transform, List<Graphic>>();
        private readonly Vector3[] _corners = new Vector3[4];
        private readonly List<(int Id, Rect Area)> _blockers = new List<(int Id, Rect Area)>();

        private BattleController.BattleState _state;
        private string _stateName;
        private int _hoverId;
        private Intent _hoverIntent;
        private string _hoverTitle;
        private string _hoverBody;

        public static bool Shown { get; private set; }

        public static void Ensure()
        {
            if (_instance != null)
            {
                return;
            }
            var go = new GameObject("PeglinEnemyIntents");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            _instance = go.AddComponent<IntentHud>();
        }

        public static Intent CurrentIntent(Enemy enemy)
        {
            if (_instance == null || enemy == null || !Shown)
            {
                return null;
            }
            return _instance._intents.TryGetValue(enemy.GetInstanceID(), out Intent intent) && intent.Main.Kind != IntentKind.None ? intent : null;
        }

        public static string StatusEnumName(int type) => Enum.IsDefined(typeof(StatusEffectType), type) ? ((StatusEffectType)type).ToString() : null;

        private void Awake()
        {
            _icons = new OrbIcons(_reader.StatusIcon);
            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasRect = (RectTransform)canvasObject.transform;
            _badge = new IncomingBadge(canvasObject.transform, null);
            _tooltip = new IntentTooltip(canvasObject.transform, null);
            PredictionLog.Subscribe();
        }

        private void Update()
        {
            if (Time.unscaledTime < _errorUntil)
            {
                return;
            }
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                // Never let a surprise in the game's state spam errors every frame: hide, log, and try again later.
                Shown = false;
                HideAll();
                _errorUntil = Time.unscaledTime + 2f;
                LogOnce(e);
            }
        }

        private string _lastError;

        private void LogOnce(Exception e)
        {
            string text = $"{e.GetType().Name}: {e.Message}";
            if (text != _lastError)
            {
                _lastError = text;
                ModLog.Error($"Intents hit an error and are hidden for a moment: {e}");
            }
        }

        private void Tick()
        {
            if (Plugin.ToggleKey.Value.IsDown())
            {
                Plugin.Enabled.Value = !Plugin.Enabled.Value;
                ModLog.Info($"Enemy intents {(Plugin.Enabled.Value ? "on" : "off")}.");
            }
            if (Plugin.Enabled.Value)
            {
                FindBattle();
            }
            bool inBattle = _manager != null && _battle != null && _manager.isActiveAndEnabled;
            string state = inBattle ? StateName(BattleController.CurrentBattleState) : null;

            bool show = IntentVisibility.Show(Plugin.Enabled.Value, inBattle, state, inBattle && _manager.EnemiesActing, IntentsApi.AllowsIntents(), MenuOpen());
            Shown = show;
            if (!show)
            {
                HideAll();
                if (!inBattle)
                {
                    Forget();
                }
                return;
            }

            float now = Time.unscaledTime;
            if (now >= _nextCanvasSync)
            {
                _nextCanvasSync = now + 1f;
                SyncCanvas();
                FindFont();
            }
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + RefreshSeconds;
                Refresh();
            }
            Position();
            Hover();
        }

        /// <summary>The state's name, made only when the state changes (this is asked every frame).</summary>
        private string StateName(BattleController.BattleState state)
        {
            if (_stateName == null || state != _state)
            {
                _state = state;
                _stateName = state.ToString();
            }
            return _stateName;
        }

        /// <summary>The pause menu, or a window the game hides its own battle UI for (deck view, map, tutorial).</summary>
        private static bool MenuOpen()
        {
            try
            {
                return PauseMenu.Paused || GameBlockingWindow.windowOpen;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void FindBattle()
        {
            if ((_manager != null && _battle != null) || Time.unscaledTime < _nextSearch)
            {
                return;
            }
            _nextSearch = Time.unscaledTime + 1f;
            if (_manager == null)
            {
                _manager = FindObjectOfType<EnemyManager>();
            }
            if (_battle == null)
            {
                _battle = FindObjectOfType<BattleController>();
            }
        }

        private void Forget()
        {
            if (_views.Count == 0 && _intents.Count == 0 && _manager == null)
            {
                return;
            }
            foreach (IntentView view in _views.Values)
            {
                view.Destroy();
            }
            _views.Clear();
            _intents.Clear();
            _reader.Forget();
            _manager = null;
            _battle = null;
            _font = null;
        }

        private void HideAll()
        {
            foreach (IntentView view in _views.Values)
            {
                view.SetVisible(false);
            }
            _badge.Hide();
            HideTooltips();
        }

        private void Refresh()
        {
            // Status icons come and go, so the UI parts above each enemy are gathered again on every refresh.
            _uiParts.Clear();
            Board board = _reader.Read(_manager);
            Dictionary<int, Intent> predicted = TurnSimulator.Predict(board);
            _intents.Clear();
            foreach (KeyValuePair<int, Enemy> entry in _reader.EnemiesById)
            {
                Intent intent = IntentsApi.Provided(entry.Value);
                if (intent == null)
                {
                    predicted.TryGetValue(entry.Key, out intent);
                }
                if (intent != null)
                {
                    _intents[entry.Key] = intent;
                }
            }

            float scale = Plugin.Scale.Value;
            foreach (KeyValuePair<int, Intent> entry in _intents)
            {
                if (!_views.TryGetValue(entry.Key, out IntentView view))
                {
                    view = new IntentView(_canvasRect, _font) { EnemyId = entry.Key };
                    _views[entry.Key] = view;
                }
                view.Show(entry.Value, _icons, scale, Plugin.ShowMoveIntents.Value);
            }
            _gone.Clear();
            foreach (int id in _views.Keys)
            {
                if (!_intents.ContainsKey(id))
                {
                    _gone.Add(id);
                }
            }
            foreach (int id in _gone)
            {
                _views[id].Destroy();
                _views.Remove(id);
            }

            IncomingSummary incoming = IncomingDamage.Sum(_intents.Values, _reader.PlayerBallwark());
            if (Plugin.ShowIncoming.Value)
            {
                _badge.Show(incoming, _icons, scale);
            }
            else
            {
                _badge.Hide();
            }
        }

        private Camera GameCamera => Camera.main;

        private Camera CanvasCamera => _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;

        private void Position()
        {
            Camera camera = GameCamera;
            if (camera == null)
            {
                HideAll();
                return;
            }
            float time = Time.unscaledTime;
            Rect screen = _canvasRect.rect;

            // Where every enemy's body and health bar are on screen, so an intent never lands on another enemy.
            _blockers.Clear();
            foreach (KeyValuePair<int, Enemy> entry in _reader.EnemiesById)
            {
                Enemy other = entry.Value;
                if (other == null)
                {
                    continue;
                }
                SpriteRenderer body = other.GetComponent<SpriteRenderer>();
                if (body != null && body.sprite != null && body.enabled)
                {
                    // Sprites have empty space around them; only the middle counts.
                    Rect sprite = CanvasRect(camera, body.bounds.min, body.bounds.max);
                    _blockers.Add((entry.Key, Inset(sprite, 0.15f)));
                }
                if (WorldBox(other.HealthBarObj != null ? other.HealthBarObj.transform : null, out Rect bar))
                {
                    _blockers.Add((entry.Key, CanvasRect(camera, bar.min, bar.max)));
                }
            }

            foreach (IntentView view in _views.Values)
            {
                if (!view.Visible)
                {
                    continue;
                }
                if (!_reader.EnemiesById.TryGetValue(view.EnemyId, out Enemy enemy) || enemy == null)
                {
                    view.SetVisible(false);
                    continue;
                }
                Vector2 size = view.Rect.sizeDelta * view.Rect.localScale.x;
                Vector2 offset = new Vector2(Plugin.OffsetX.Value, Plugin.OffsetY.Value);

                // First choice: above the enemy, its health bar and its status icons.
                Vector3 top = TopOf(enemy.transform, enemy.GetComponent<SpriteRenderer>());
                top.y = Mathf.Max(top.y, UiTop(enemy.HealthBarObj != null ? enemy.HealthBarObj.transform : null), UiTop(StatusRow(enemy)));
                Vector2 point = ToCanvas(camera, top) + new Vector2(0f, GapAboveEnemy) + offset;

                // Too tall for the screen (Leshy), or sitting on another enemy: beside the enemy's own health bar.
                bool offScreen = point.y + size.y + ScreenMargin > screen.yMax;
                if ((offScreen || Overlaps(view.EnemyId, point, size)) && WorldBox(enemy.HealthBarObj != null ? enemy.HealthBarObj.transform : null, out Rect ownBar))
                {
                    Rect bar = CanvasRect(camera, ownBar.min, ownBar.max);
                    point = new Vector2(bar.xMax + GapBesideBar + size.x * 0.5f, bar.center.y - size.y * 0.5f) + offset;
                }

                // Always fully on screen.
                point.y = Mathf.Clamp(point.y, screen.yMin + ScreenMargin, screen.yMax - size.y - ScreenMargin);
                point.x = Mathf.Clamp(point.x, screen.xMin + size.x * 0.5f + ScreenMargin, screen.xMax - size.x * 0.5f - ScreenMargin);
                float bob = Plugin.Bob.Value ? Mathf.Sin(time * 3.2f + (view.EnemyId % 7)) * 3f : 0f;
                view.MoveTo(point, bob);
            }
            if (_badge.Visible)
            {
                Transform player = Reflect.Get<Transform>(_manager, "_playerTransform");
                if (player == null)
                {
                    _badge.Hide();
                }
                else
                {
                    Vector3 top = TopOf(player, player.GetComponentInChildren<SpriteRenderer>());
                    // Above Peglin's status icons (Ballwark and the rest), so the badge never covers them.
                    PlayerStatusEffectController status = _reader.PlayerStatusController();
                    top.y = Mathf.Max(top.y, UiTop(status != null ? StatusRow(Reflect.Get<StatusEffectIconManager>(status, "_statusEffectUI")) : null));
                    _badge.MoveTo(ToCanvas(camera, top) + new Vector2(0f, GapAbovePeglin));
                }
            }
        }

        private static Transform StatusRow(Enemy enemy) => StatusRow(Reflect.Get<StatusEffectIconManager>(enemy, "_statusEffectUI"));

        private static Transform StatusRow(StatusEffectIconManager icons)
        {
            if (icons == null)
            {
                return null;
            }
            return icons.horizontalContainer != null ? icons.horizontalContainer : icons.transform;
        }

        /// <summary>
        /// The highest world y of the visible UI under <paramref name="root"/> (health bar, status icons), or -infinity.
        /// Damage pop-ups are left out, since they rise and vanish. Only UI drawn in the world (or on the game camera)
        /// counts; screen overlays have no world height.
        /// </summary>
        private float UiTop(Transform root) => WorldBox(root, out Rect box) ? box.yMax : float.NegativeInfinity;

        /// <summary>True if an intent with its bottom centre at <paramref name="point"/> covers another enemy's body or health bar.</summary>
        private bool Overlaps(int enemyId, Vector2 point, Vector2 size)
        {
            var intent = new Rect(point.x - size.x * 0.5f, point.y, size.x, size.y);
            foreach ((int id, Rect area) in _blockers)
            {
                if (id != enemyId && intent.Overlaps(area))
                {
                    return true;
                }
            }
            return false;
        }

        private Rect CanvasRect(Camera camera, Vector3 worldMin, Vector3 worldMax)
        {
            Vector2 a = ToCanvas(camera, worldMin);
            Vector2 b = ToCanvas(camera, worldMax);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Rect Inset(Rect rect, float fraction)
        {
            float dx = rect.width * fraction;
            float dy = rect.height * fraction;
            return Rect.MinMaxRect(rect.xMin + dx, rect.yMin + dy, rect.xMax - dx, rect.yMax - dy);
        }

        /// <summary>
        /// The world-space box around the visible UI under <paramref name="root"/> (health bar, status icons). Damage
        /// pop-ups are left out, since they rise and vanish. Only UI drawn in the world (or on the game camera) counts;
        /// screen overlays have no world position.
        /// </summary>
        private bool WorldBox(Transform root, out Rect box)
        {
            box = default;
            if (root == null)
            {
                return false;
            }
            if (!_uiParts.TryGetValue(root, out List<Graphic> parts))
            {
                parts = new List<Graphic>();
                foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(false))
                {
                    if (graphic.GetComponentInParent<FloatingText>() != null)
                    {
                        continue;
                    }
                    Canvas canvas = graphic.canvas;
                    if (canvas == null || canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        continue;
                    }
                    parts.Add(graphic);
                }
                _uiParts[root] = parts;
            }
            bool any = false;
            float xMin = float.PositiveInfinity, yMin = float.PositiveInfinity, xMax = float.NegativeInfinity, yMax = float.NegativeInfinity;
            foreach (Graphic graphic in parts)
            {
                if (graphic == null || !graphic.enabled || !graphic.gameObject.activeInHierarchy || graphic.color.a <= 0.01f)
                {
                    continue;
                }
                graphic.rectTransform.GetWorldCorners(_corners);
                foreach (Vector3 corner in _corners)
                {
                    xMin = Mathf.Min(xMin, corner.x);
                    yMin = Mathf.Min(yMin, corner.y);
                    xMax = Mathf.Max(xMax, corner.x);
                    yMax = Mathf.Max(yMax, corner.y);
                }
                any = true;
            }
            if (any)
            {
                box = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
            return any;
        }

        /// <summary>The top centre of a sprite (or of its transform when it has none), in world space.</summary>
        private static Vector3 TopOf(Transform transform, SpriteRenderer renderer)
        {
            if (renderer != null && renderer.sprite != null)
            {
                Bounds bounds = renderer.bounds;
                return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }
            return transform.position;
        }

        private Vector2 ToCanvas(Camera camera, Vector3 world)
        {
            Vector3 screen = camera.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, CanvasCamera, out Vector2 local);
            return local;
        }

        private void Hover()
        {
            Vector2 mouse = Input.mousePosition;
            Camera camera = CanvasCamera;
            foreach (IntentView view in _views.Values)
            {
                if (!view.Visible || view.Intent == null || !RectTransformUtility.RectangleContainsScreenPoint(view.Rect, mouse, camera))
                {
                    continue;
                }
                if (view.EnemyId != _hoverId || view.Intent != _hoverIntent)
                {
                    // Built once per hovered intent, not every frame.
                    _reader.EnemiesById.TryGetValue(view.EnemyId, out Enemy enemy);
                    _hoverId = view.EnemyId;
                    _hoverIntent = view.Intent;
                    _hoverTitle = GameReader.DisplayName(enemy);
                    _hoverBody = IntentText.Describe(view.Intent, _reader.StatusName);
                }
                ShowTooltip(view.EnemyId, _hoverTitle, _hoverBody, view.Rect);
                return;
            }
            if (_badge.Visible && RectTransformUtility.RectangleContainsScreenPoint(_badge.Rect, mouse, camera))
            {
                ShowTooltip("incoming", "Incoming", IncomingDamage.Describe(_badge.Summary), _badge.Rect);
                return;
            }
            HideTooltips();
        }

        /// <summary>The game's own tooltip when it can be used (on the game camera), otherwise the mod's parchment box.</summary>
        private void ShowTooltip(object key, string title, string body, RectTransform anchor)
        {
            if (_canvas.renderMode == RenderMode.ScreenSpaceCamera && _gameTooltip.Show(key, title, body, anchor))
            {
                _tooltip.Hide();
                return;
            }
            _gameTooltip.Hide();
            _tooltip.Show(title, body, anchor.anchoredPosition, _canvasRect.rect);
        }

        private void HideTooltips()
        {
            _gameTooltip.Hide();
            _tooltip.Hide();
        }

        /// <summary>Logs fresh predictions right as the enemies start acting (called from a patch on EnemyManager.TakeTurns).</summary>
        internal static void OnEnemyTurnStarting(EnemyManager manager)
        {
            if (_instance == null || Plugin.LogPredictions == null || !Plugin.LogPredictions.Value)
            {
                return;
            }
            try
            {
                var reader = new GameReader();
                Board board = reader.Read(manager, turnStarted: true);
                Dictionary<int, Intent> predicted = TurnSimulator.Predict(board);
                var intents = new Dictionary<int, Intent>();
                foreach (KeyValuePair<int, Enemy> entry in reader.EnemiesById)
                {
                    Intent intent = IntentsApi.Provided(entry.Value);
                    if (intent == null)
                    {
                        predicted.TryGetValue(entry.Key, out intent);
                    }
                    if (intent != null)
                    {
                        intents[entry.Key] = intent;
                    }
                }
                PredictionLog.Predictions(reader.EnemiesById, intents, StatusEnumName, IncomingDamage.Sum(intents.Values, reader.PlayerBallwark()));
            }
            catch (Exception e)
            {
                ModLog.Warn($"Couldn't log predictions: {e.GetType().Name}: {e.Message}");
            }
        }

        /// <summary>
        /// Draw on the game camera just under the game's tooltips, so intents sit over the enemies but under the
        /// game's tooltips (they hide while a menu is open; see MenuOpen). Falls back to an overlay when the game camera isn't there yet.
        /// </summary>
        private void SyncCanvas()
        {
            Camera camera = GameCamera;
            TooltipManager tooltips = TooltipManager.Instance != null ? TooltipManager.Instance : FindObjectOfType<TooltipManager>();
            Canvas reference = tooltips != null ? tooltips.GetComponent<Canvas>() : null;
            if (reference != null && camera != null && reference.worldCamera == null)
            {
                // The tooltip canvas lives across scenes and loses its camera on each load; the game only reconnects it
                // the first time it shows a tooltip, and until then the canvas acts as an overlay. Reconnect it the same
                // way, so the intents' tooltips use the game's tooltip from the first hover.
                reference.worldCamera = camera;
            }
            if (camera == null || reference == null || reference.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = reference != null ? reference.sortingOrder - 1 : 5;
                return;
            }
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = camera;
            _canvas.sortingLayerID = reference.sortingLayerID;
            _canvas.sortingOrder = reference.sortingOrder - 1;
            float distance = reference.renderMode == RenderMode.ScreenSpaceCamera ? reference.planeDistance : 10f;
            _canvas.planeDistance = Mathf.Clamp(distance, camera.nearClipPlane + 0.01f, camera.farClipPlane - 0.01f);
            if (!_loggedCanvas)
            {
                _loggedCanvas = true;
                ModLog.Info($"Intents drawn on camera {camera.name}, sorting layer {SortingLayer.IDToName(_canvas.sortingLayerID)} order {_canvas.sortingOrder}.");
            }
        }

        /// <summary>Use the font of the enemies' health numbers, so intents match the game.</summary>
        private void FindFont()
        {
            if (_font != null || Time.unscaledTime < _nextFontSearch)
            {
                return;
            }
            _nextFontSearch = Time.unscaledTime + 2f;
            if (_manager != null && _manager.Enemies != null)
            {
                foreach (Enemy enemy in _manager.Enemies)
                {
                    TextMeshProUGUI health = Reflect.Get<TextMeshProUGUI>(enemy, "_healthText");
                    if (health != null && health.font != null)
                    {
                        _font = health.font;
                        break;
                    }
                }
            }
            if (_font == null)
            {
                return;
            }
            foreach (IntentView view in _views.Values)
            {
                view.ApplyFont(_font);
            }
            _badge.ApplyFont(_font);
            _tooltip.ApplyFont(_font);
        }
    }
}
