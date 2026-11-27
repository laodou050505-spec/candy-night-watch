// 全屏淡入淡出（VR 360° 全视场无缝黑幕球）：包裹相机 360° 内表面 + ZTest Always，
// 彻底解决 ScreenSpaceCamera Canvas 在双目立体宽 FOV 下“画面中间出现一块黑色方块遮挡”的问题。
using System.Collections;
using UnityEngine;

namespace TrickOrFreeze.UI
{
    public class ScreenFade : MonoBehaviour
    {
        public static ScreenFade Instance { get; private set; }
        static readonly int ID_Color = Shader.PropertyToID("_Color");

        Renderer _sphereRend;
        Material _fadeMat;
        float _alpha;

        public static ScreenFade Create(Camera cam)
        {
            var go = new GameObject("ScreenFade");
            go.transform.SetParent(cam.transform, false);
            return go.AddComponent<ScreenFade>();
        }

        void Awake()
        {
            Instance = this;
            // 清理场景中旧版 ScreenSpaceCamera Canvas 及黑色 Image，避免在双目视场中央产生黑块遮挡
            var oldCanvas = GetComponent<Canvas>();
            if (oldCanvas) oldCanvas.enabled = false;
            var oldGroup = GetComponent<CanvasGroup>();
            if (oldGroup) { oldGroup.alpha = 0f; oldGroup.blocksRaycasts = false; }
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var ch = transform.GetChild(i);
                if (ch.name != "VrFadeSphere") ch.gameObject.SetActive(false);
            }
            EnsureFadeSphere();
            SetAlpha(0f);
        }

        void EnsureFadeSphere()
        {
            if (_sphereRend && _fadeMat) return;
            var existing = transform.Find("VrFadeSphere");
            GameObject sp;
            if (existing) sp = existing.gameObject;
            else
            {
                sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sp.name = "VrFadeSphere";
                var col = sp.GetComponent<Collider>();
                if (col) Destroy(col);
                sp.transform.SetParent(transform, false);
            }
            sp.transform.localPosition = Vector3.zero;
            sp.transform.localRotation = Quaternion.identity;
            // 半径 0.35m（远大于 nearClipPlane，避免近平面裁切；配合 ZTest Always 永远覆盖全视场 360°）
            sp.transform.localScale = Vector3.one * 0.7f;

            _sphereRend = sp.GetComponent<Renderer>();
            _sphereRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _sphereRend.receiveShadows = false;
            _sphereRend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _sphereRend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var resMat = Resources.Load<Material>("VrScreenFade");
            if (resMat) _fadeMat = new Material(resMat);
            else
            {
                var sh = Shader.Find("TrickOrFreeze/VrScreenFade") ?? Shader.Find("Universal Render Pipeline/Unlit");
                _fadeMat = new Material(sh);
            }
            _sphereRend.sharedMaterial = _fadeMat;
        }

        void OnDestroy()
        {
            if (_fadeMat) Destroy(_fadeMat);
        }

        void SetAlpha(float a)
        {
            _alpha = Mathf.Clamp01(a);
            if (!_sphereRend) EnsureFadeSphere();
            bool visible = _alpha > 0.002f;
            if (_sphereRend.enabled != visible) _sphereRend.enabled = visible;
            if (visible && _fadeMat) _fadeMat.SetColor(ID_Color, new Color(0f, 0f, 0f, _alpha));
        }

        /// <summary>立刻全黑（启动时等座位校准用）</summary>
        public void HoldBlack() { StopAllCoroutines(); SetAlpha(1f); }

        /// <summary>从当前黑度淡入到全亮</summary>
        public void FadeIn(float sec = 0.5f) { StopAllCoroutines(); StartCoroutine(CoIn(sec)); }

        IEnumerator CoIn(float b)
        {
            float a0 = _alpha;
            if (b <= 0.001f) { SetAlpha(0f); yield break; }
            for (float t = 0; t < b; t += Time.unscaledDeltaTime) { SetAlpha(a0 * (1f - t / b)); yield return null; }
            SetAlpha(0f);
        }

        /// <summary>黑下来 → 执行 mid → 亮起来</summary>
        public void Run(System.Action mid, float outSec = 0.35f, float inSec = 0.45f)
        {
            StopAllCoroutines();
            StartCoroutine(Co(mid, outSec, inSec));
        }

        IEnumerator Co(System.Action mid, float a, float b)
        {
            float a0 = _alpha;
            for (float t = 0; t < a; t += Time.unscaledDeltaTime) { SetAlpha(Mathf.Lerp(a0, 1f, t / a)); yield return null; }
            SetAlpha(1f);
            mid?.Invoke();
            yield return null; yield return null;
            for (float t = 0; t < b; t += Time.unscaledDeltaTime) { SetAlpha(1f - t / b); yield return null; }
            SetAlpha(0f);
        }
    }
}
