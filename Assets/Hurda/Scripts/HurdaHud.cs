using UnityEngine;
using UnityEngine.UI;
using Wrenchkin;

namespace Hurda
{
    /// <summary>uGUI built entirely in code. No EventSystem: taps are hit-tested by the bootstrap.</summary>
    internal sealed class HurdaHud
    {
        static readonly string[] SlotNames = { "WHEELS", "MOTOR", "BATTERY", "CARRIER" };
        readonly GameObject canvasObject;
        readonly Font font;
        readonly RectTransform safe;
        readonly Text distance, best, overlayDistance, tap;
        readonly RectTransform batteryFill;
        readonly Image batteryFillImage, dim;
        readonly Text gasHint, brakeHint;
        readonly RectTransform[] buttons = new RectTransform[4];
        readonly Text[] buttonLabels = new Text[4];
        readonly GameObject overlay;
        Rect lastSafe;
        float hintAlpha = .45f;
        bool hintFading;

        public HurdaHud()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasObject = new GameObject("Hurda HUD");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            safe = NewRect("Safe", canvasObject.transform);
            Stretch(safe);
            ApplySafeArea();

            distance = NewText("Distance", safe, 96, TextAnchor.UpperCenter, Color.white);
            Place(distance.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -20), new Vector2(700, 130));
            best = NewText("Best", safe, 40, TextAnchor.UpperLeft, new Color(1, 1, 1, .8f));
            Place(best.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -24), new Vector2(520, 60));

            var barBack = NewRect("Battery", safe);
            Place(barBack, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(360, 36));
            var back = barBack.gameObject.AddComponent<Image>();
            back.color = new Color(0, 0, 0, .45f);
            back.raycastTarget = false;
            var fill = NewRect("Fill", barBack);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one;
            fill.offsetMin = new Vector2(4, 4); fill.offsetMax = new Vector2(-4, -4);
            batteryFill = fill;
            batteryFillImage = fill.gameObject.AddComponent<Image>();
            batteryFillImage.raycastTarget = false;

            gasHint = NewText("GasHint", safe, 54, TextAnchor.LowerRight, new Color(1, 1, 1, hintAlpha));
            Place(gasHint.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 30), new Vector2(500, 90));
            gasHint.text = "GAS  >>";
            brakeHint = NewText("BrakeHint", safe, 54, TextAnchor.LowerLeft, new Color(1, 1, 1, hintAlpha));
            Place(brakeHint.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 30), new Vector2(500, 90));
            brakeHint.text = "<<  BRAKE";

            var overlayRect = NewRect("Overlay", safe);
            Stretch(overlayRect);
            overlay = overlayRect.gameObject;
            dim = overlay.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, .5f);
            dim.raycastTarget = false;
            overlayDistance = NewText("EndDistance", overlayRect, 150, TextAnchor.MiddleCenter, Color.white);
            Place(overlayDistance.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 110), new Vector2(1000, 220));
            tap = NewText("Tap", overlayRect, 84, TextAnchor.MiddleCenter, new Color(1f, .8f, .4f));
            Place(tap.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -30), new Vector2(600, 120));
            tap.text = "TAP";
            for (int i = 0; i < 4; i++)
            {
                var b = NewRect("Part" + i, overlayRect);
                Place(b, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2((i - 1.5f) * 300f, 140), new Vector2(280, 120));
                var img = b.gameObject.AddComponent<Image>();
                img.color = new Color(1, 1, 1, .18f);
                img.raycastTarget = false;
                buttons[i] = b;
                var label = NewText("Label", b, 36, TextAnchor.MiddleCenter, Color.white);
                Stretch(label.rectTransform);
                buttonLabels[i] = label;
            }
            ShowOverlay(true, -1f);
            SetBattery(1f);
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            r.anchorMin = aMin; r.anchorMax = aMax;
            r.pivot = aMin; // all callers use point anchors
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        Text NewText(string name, Transform parent, int size, TextAnchor anchor, Color color)
        {
            var r = NewRect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        void ApplySafeArea()
        {
            var s = Screen.safeArea;
            lastSafe = s;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            safe.anchorMin = new Vector2(s.xMin / w, s.yMin / h);
            safe.anchorMax = new Vector2(s.xMax / w, s.yMax / h);
            safe.offsetMin = Vector2.zero; safe.offsetMax = Vector2.zero;
        }

        public void SetDistance(float meters, float bestMeters)
        {
            distance.text = Mathf.FloorToInt(meters) + " m";
            best.text = "BEST " + Mathf.FloorToInt(bestMeters) + " m";
        }

        public void SetBattery(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            batteryFill.anchorMax = new Vector2(fraction, 1);
            batteryFillImage.color = Color.Lerp(new Color(.95f, .25f, .2f), new Color(.45f, .9f, .5f), fraction);
        }

        /// <summary>endDistance &lt; 0 hides the distance line (start overlay).</summary>
        public void ShowOverlay(bool on, float endDistance)
        {
            overlay.SetActive(on);
            overlayDistance.text = endDistance < 0 ? "" : Mathf.FloorToInt(endDistance) + " m";
        }

        public void SetPartLabels(Profile p)
        {
            int[] values = { p.wheels, p.motor, p.battery, p.carrier };
            for (int i = 0; i < 4; i++) buttonLabels[i].text = SlotNames[i] + "\n" + (values[i] == 2 ? "B" : "A");
        }

        /// <summary>Returns the part slot under the screen point, or -1.</summary>
        public int HitPart(Vector2 screenPoint)
        {
            if (!overlay.activeInHierarchy) return -1;
            for (int i = 0; i < 4; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint(buttons[i], screenPoint, null)) return i;
            return -1;
        }

        public void FirstInput() { hintFading = true; }

        public void Tick(float unscaledDt)
        {
            if (Screen.safeArea != lastSafe) ApplySafeArea();
            if (hintFading && hintAlpha > 0f)
            {
                hintAlpha = Mathf.Max(0f, hintAlpha - unscaledDt * .8f);
                gasHint.color = new Color(1, 1, 1, hintAlpha);
                brakeHint.color = new Color(1, 1, 1, hintAlpha);
            }
            if (overlay.activeSelf)
                tap.color = new Color(1f, .8f, .4f, .65f + .35f * Mathf.Sin(Time.unscaledTime * 6f));
        }

        public void Dispose()
        {
            if (canvasObject) Object.Destroy(canvasObject);
        }
    }
}
