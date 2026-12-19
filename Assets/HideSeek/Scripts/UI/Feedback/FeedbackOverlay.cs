using Game.HideSeek.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.HideSeek.UI
{
    /// <summary>
    /// The screen effects, on their own canvas so the rest of the HUD is never redrawn by them: the dark vignette
    /// (tension and the caught slam), coloured edge flashes (caught, hurt, inside a secret wall), the hit tick by the
    /// crosshair and the "Watching" card while spectating. Reads <see cref="ScreenFeedback"/>; changes only colours,
    /// sizes and one text, so nothing is allocated while playing. The vignette picture is drawn once at startup.
    /// </summary>
    public sealed class FeedbackOverlay : MonoBehaviour
    {
        [SerializeField] private FeedbackProfile _profile;
        [SerializeField] private MatchEventChannel _channel;
        [SerializeField] private SpectatorCameraController _spectator;
        [SerializeField] private Image _vignette;
        [SerializeField] private Image _edge;
        [SerializeField] private Image _fill;
        [SerializeField] private RectTransform _hitMarker;
        [SerializeField] private Graphic[] _hitMarkerParts = new Graphic[0];
        [SerializeField] private CanvasGroup _card;
        [SerializeField] private TMP_Text _cardName;

        private Color _flashColor;
        private float _flashStart = -10f, _flashSeconds = 1f;
        private float _slam, _hitStart = -10f, _cardStart = -10f, _escapeStart = -10f;
        private float _shownTension;

        private void Awake()
        {
            var sprite = MakeVignette();
            _vignette.sprite = sprite;
            _edge.sprite = sprite;
            _vignette.color = Color.clear;
            _edge.color = Color.clear;
            _fill.color = Color.clear;
            _hitMarker.gameObject.SetActive(false);
            _card.alpha = 0f;
        }

        private void OnEnable()
        {
            ScreenFeedback.Flashed += OnFlash;
            ScreenFeedback.VignetteSlammed += OnSlam;
            ScreenFeedback.HitConfirmed += OnHit;
            ScreenFeedback.Escaped += OnEscaped;
            if (_spectator != null) _spectator.TargetChanged += OnTargetChanged;
        }

        private void OnDisable()
        {
            ScreenFeedback.Flashed -= OnFlash;
            ScreenFeedback.VignetteSlammed -= OnSlam;
            ScreenFeedback.HitConfirmed -= OnHit;
            ScreenFeedback.Escaped -= OnEscaped;
            if (_spectator != null) _spectator.TargetChanged -= OnTargetChanged;
        }

        private void OnFlash(Color color, float seconds)
        {
            _flashColor = color;
            _flashSeconds = Mathf.Max(0.05f, seconds);
            _flashStart = Time.unscaledTime;
        }

        private void OnSlam(float strength) => _slam = Mathf.Max(_slam, strength);
        private void OnEscaped() => _escapeStart = Time.unscaledTime;

        private void OnHit()
        {
            _hitStart = Time.unscaledTime;
            _hitMarker.gameObject.SetActive(true);
        }

        private void OnTargetChanged(ActorId id)
        {
            var view = _channel.View;
            if (!id.IsValid || view == null)
            {
                _cardStart = -10f;
                return;
            }
            _cardName.SetText(view.NameOf(id));
            _cardStart = Time.unscaledTime;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            // Vignette: lasting tension, a beat on each heartbeat, and the slam when caught.
            float pulse = ScreenFeedback.HeartPulse;
            ScreenFeedback.HeartPulse = Mathf.Max(0f, pulse - dt * 4f);
            _shownTension = Mathf.MoveTowards(_shownTension, ScreenFeedback.Tension, dt * 1.5f);
            if (now - _escapeStart < 1f) _shownTension = Mathf.Min(_shownTension, ScreenFeedback.Tension);
            _slam = Mathf.Max(0f, _slam - dt * 0.9f);
            float dark = Mathf.Max(_shownTension * (1f + pulse * 0.35f), _slam);
            _vignette.color = new Color(0f, 0f, 0f, Mathf.Clamp01(dark));

            // Edge flash and a faint full-screen wash, or the secret-wall tint.
            float k = (now - _flashStart) / _flashSeconds;
            Color edge = Color.clear;
            if (k < 1f)
            {
                float fade = (1f - k) * (1f - k);
                edge = _flashColor;
                edge.a *= fade;
                Color fill = _flashColor;
                fill.a *= fade * 0.3f;
                _fill.color = fill;
            }
            else if (_fill.color.a > 0f) _fill.color = Color.clear;
            if (ScreenFeedback.InsideWall)
            {
                Color tint = _profile.WallTint;
                tint.a *= 0.75f + 0.25f * Mathf.Sin(now * 6f);
                if (tint.a > edge.a) edge = tint;
            }
            _edge.color = edge;

            // Hit tick: pops out and fades.
            if (_hitMarker.gameObject.activeSelf)
            {
                float h = (now - _hitStart) / _profile.HitMarkerSeconds;
                if (h >= 1f) _hitMarker.gameObject.SetActive(false);
                else
                {
                    float s = 1f + 0.6f * (1f - (1f - h) * (1f - h));
                    _hitMarker.localScale = new Vector3(s, s, 1f);
                    Color c = new Color(1f, 1f, 1f, 1f - h * h);
                    for (int i = 0; i < _hitMarkerParts.Length; i++) _hitMarkerParts[i].color = c;
                }
            }

            // Watching card: in, hold, out.
            float t = now - _cardStart;
            float total = _profile.CardSeconds;
            float a = t < 0f || t > total ? 0f : Mathf.Min(1f, t / 0.15f, (total - t) / 0.4f);
            if (!Mathf.Approximately(_card.alpha, a)) _card.alpha = a;
        }

        /// <summary>Clear in the middle, solid at the corners. Made once.</summary>
        private static Sprite MakeVignette()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vignette" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v) / 1.414f;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, r));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
