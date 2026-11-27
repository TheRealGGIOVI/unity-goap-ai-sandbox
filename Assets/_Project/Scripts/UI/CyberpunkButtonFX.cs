using GoapSandbox.Audio;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GoapSandbox.UI
{
    /// <summary>
    /// Adds responsive Cyberpunk hover/click polish (SFX, color shift, left accent bar glow, subtle scale)
    /// to any uGUI button.
    /// </summary>
    public sealed class CyberpunkButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private UnityEngine.UI.Image _bg;
        private UnityEngine.UI.Image _leftBar;
        private Color _normalColor;
        private Color _hoverColor;
        private Color _barNormal;
        private Color _barHover;
        private bool _hovered;

        public void Init(
            UnityEngine.UI.Image bg,
            Color normalColor,
            Color hoverColor,
            UnityEngine.UI.Image leftBar = null,
            Color? accentColor = null)
        {
            _bg = bg;
            _normalColor = normalColor;
            _hoverColor = hoverColor;
            _leftBar = leftBar;
            if (leftBar != null)
            {
                _barNormal = accentColor ?? leftBar.color;
                _barHover = Color.Lerp(_barNormal, Color.white, 0.45f);
            }
            if (_bg != null) _bg.color = _normalColor;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            CyberpunkAudioSynth.Instance?.PlayUiHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            CyberpunkAudioSynth.Instance?.PlayUiClick();
        }

        private void OnDisable()
        {
            _hovered = false;
            transform.localScale = Vector3.one;
            if (_bg != null) _bg.color = _normalColor;
            if (_leftBar != null) _leftBar.color = _barNormal;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime * 14f;
            Vector3 targetScale = _hovered ? new Vector3(1.03f, 1.03f, 1f) : Vector3.one;
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, dt);

            if (_bg != null)
            {
                _bg.color = Color.Lerp(_bg.color, _hovered ? _hoverColor : _normalColor, dt);
            }
            if (_leftBar != null)
            {
                _leftBar.color = Color.Lerp(_leftBar.color, _hovered ? _barHover : _barNormal, dt);
            }
        }
    }
}
