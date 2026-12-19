using UnityEngine;
using UnityEngine.EventSystems;

namespace MonsterTower
{
    // Press feedback for every button: squash down on touch, spring back past 1 on release.
    public class Squish : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform edge; bool down; float s = 1, v;
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { if (down) v += 4; down = false; }
        public void OnPointerExit(PointerEventData e) { down = false; }
        void Update()
        {
            float target = down ? 0.9f : 1f, dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            v += (target - s) * 400 * dt; v *= Mathf.Exp(-18 * dt); s += v * dt;
            if (Mathf.Abs(s - 1) < 0.0005f && Mathf.Abs(v) < 0.001f && !down) { s = 1; v = 0; }
            transform.localScale = new Vector3(s, s, 1);
            if (edge) edge.localScale = transform.localScale;
        }
    }
}
