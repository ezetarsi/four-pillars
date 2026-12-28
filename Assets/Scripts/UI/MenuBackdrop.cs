using FourPillars.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FourPillars.UI
{
    /// <summary>Living picture behind the menu: the arena at sunset, both characters and sparks. Positions are for 1920x1080.</summary>
    public sealed class MenuBackdrop : MonoBehaviour
    {
        private const float Width = 1920f, Height = 1080f, Spare = 1.05f;
        private const float Follow = 3f, FocusSpeed = 5f;
        private const int Sparks = 46;

        private static readonly Color Dimmed = new Color(0.5f, 0.5f, 0.62f);

        private RectTransform stage, arena;
        private Hero hunter, rogue;
        private Image[] crystals;
        private Spark[] sparks;
        private Vector2 look;
        private string focused;

        public static MenuBackdrop Create(Transform parent, Sprite picture, Sprite hunterPicture, Sprite roguePicture)
        {
            MenuBackdrop backdrop = HudStyle.Stretch(parent, "Backdrop").gameObject.AddComponent<MenuBackdrop>();
            backdrop.Build(picture, hunterPicture, roguePicture);
            return backdrop;
        }

        /// <summary>Lights one character and leaves the other in the shade. Null lights both.</summary>
        public void Focus(string classId) => focused = classId;

        private void Build(Sprite picture, Sprite hunterPicture, Sprite roguePicture)
        {
            var middle = new Vector2(0.5f, 0.5f);
            stage = HudStyle.Box(transform, "Stage", middle, Vector2.zero, new Vector2(Width, Height));
            arena = HudStyle.Stretch(stage, "Arena");
            HudStyle.Fill(arena, Color.white).sprite = picture;

            // Over the four crystals and the sun of the picture.
            crystals = new[]
            {
                Light(arena, new Vector2(464f, 470f), 230f, new Color(1f, 0.55f, 0.15f)),
                Light(arena, new Vector2(694f, 477f), 150f, new Color(0.8f, 0.92f, 1f)),
                Light(arena, new Vector2(1226f, 477f), 150f, new Color(0.3f, 0.7f, 1f)),
                Light(arena, new Vector2(1456f, 470f), 230f, new Color(0.35f, 1f, 0.4f)),
                Light(arena, new Vector2(1250f, 245f), 620f, new Color(1f, 0.75f, 0.35f)),
            };

            hunter = new Hero(stage, "Hunter", hunterPicture, new Vector2(1115f, 938f), 800f, new Color(0.45f, 1f, 0.35f),
                new LivingImage.Loose { Center = new Vector2(0.1f, 0.42f), Radius = 0.26f, Sway = new Vector2(0.008f, 0.014f), Speed = 1.9f },
                new LivingImage.Loose { Center = new Vector2(0.78f, 0.33f), Radius = 0.15f, Sway = new Vector2(0.006f, 0.012f), Speed = 2.6f });
            rogue = new Hero(stage, "Rogue", roguePicture, new Vector2(1545f, 968f), 700f, new Color(0.65f, 0.35f, 1f),
                new LivingImage.Loose { Center = new Vector2(0.95f, 0.4f), Radius = 0.3f, Sway = new Vector2(0.008f, 0.016f), Speed = 1.8f },
                new LivingImage.Loose { Center = new Vector2(0.8f, 0.12f), Radius = 0.22f, Sway = new Vector2(0.014f, 0.006f), Speed = 1.2f });

            RectTransform air = HudStyle.Stretch(stage, "Sparks");
            sparks = new Spark[Sparks];
            for (int i = 0; i < Sparks; i++) sparks[i] = new Spark(air);
        }

        private static Image Light(Transform parent, Vector2 fromTopLeft, float size, Color color)
        {
            Image image = HudStyle.Picture(parent, "Light", new Vector2(0f, 1f), new Vector2(fromTopLeft.x, -fromTopLeft.y), Vector2.one * size, UiTheme.Current.Glow);
            image.color = color;
            return image;
        }

        private void Update()
        {
            Rect screen = ((RectTransform)transform).rect;
            stage.localScale = Vector3.one * (Mathf.Max(screen.width / Width, screen.height / Height) * Spare);

            Vector2 aim = Vector2.zero;
            if (Mouse.current != null && Application.isFocused)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                aim = new Vector2(Mathf.Clamp(mouse.x / Screen.width, 0f, 1f) - 0.5f, Mathf.Clamp(mouse.y / Screen.height, 0f, 1f) - 0.5f);
            }
            look = Vector2.Lerp(look, aim, 1f - Mathf.Exp(-Follow * Time.unscaledDeltaTime));
            stage.anchoredPosition = -look * 34f;
            float time = Time.unscaledTime;
            for (int i = 0; i < crystals.Length; i++)
            {
                Color color = crystals[i].color;
                color.a = 0.38f + 0.14f * Mathf.Sin(time * (1.1f + i * 0.23f) + i * 2f);
                crystals[i].color = color;
            }
            hunter.Update(look * -20f, focused == null, focused == HunterKit.ClassId);
            rogue.Update(look * -30f, focused == null, focused == RogueKit.ClassId);
            foreach (Spark spark in sparks) spark.Update(look * -46f);
        }

        private sealed class Hero
        {
            private readonly RectTransform root;
            private readonly LivingImage picture;
            private readonly Image halo;
            private readonly Vector2 home;
            private float light = 1f, chosen;

            public Hero(Transform parent, string name, Sprite sprite, Vector2 feet, float height, Color rim, params LivingImage.Loose[] loose)
            {
                home = new Vector2(feet.x, -feet.y);
                root = HudStyle.Box(parent, name, new Vector2(0f, 1f), home, new Vector2(height * sprite.rect.width / sprite.rect.height, height));
                root.pivot = new Vector2(0.5f, 0f);
                halo = HudStyle.Picture(root, "Halo", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * height * 1.35f, UiTheme.Current.Glow);
                halo.color = rim;
                Image shadow = HudStyle.Picture(root, "Shadow", new Vector2(0.5f, 0f), new Vector2(0f, height * 0.06f), new Vector2(height * 1.05f, height * 0.26f), UiTheme.Current.Glow);
                shadow.preserveAspect = false;
                shadow.color = new Color(0.03f, 0.01f, 0.08f, 1f);
                picture = HudStyle.Stretch(root, "Picture").gameObject.AddComponent<LivingImage>();
                picture.raycastTarget = false;
                picture.Show(sprite, loose);
            }

            public void Update(Vector2 shift, bool both, bool focus)
            {
                float step = 1f - Mathf.Exp(-FocusSpeed * Time.unscaledDeltaTime);
                light = Mathf.Lerp(light, both || focus ? 1f : 0f, step);
                chosen = Mathf.Lerp(chosen, focus ? 1f : 0f, step);
                root.anchoredPosition = home + shift;
                root.localScale = Vector3.one * (0.95f + 0.05f * light + 0.05f * chosen);
                picture.color = Color.Lerp(Dimmed, Color.white, light);
                Color glow = halo.color;
                glow.a = 0.5f * chosen;
                halo.color = glow;
            }
        }

        private sealed class Spark
        {
            private readonly RectTransform rect;
            private readonly Image image;
            private Vector2 place, speed;
            private float born, life, size;

            public Spark(Transform parent)
            {
                image = HudStyle.Picture(parent, "Spark", Vector2.zero, Vector2.zero, Vector2.one, UiTheme.Current.Glow);
                rect = image.rectTransform;
                Restart();
                // The first ones are already on their way.
                born -= Random.value * life;
            }

            private void Restart()
            {
                born = Time.unscaledTime;
                life = Random.Range(5f, 11f);
                size = Random.Range(6f, 17f);
                place = new Vector2(Random.Range(0f, Width), Random.Range(-60f, Height * 0.6f));
                speed = new Vector2(Random.Range(-14f, 22f), Random.Range(22f, 62f));
                image.color = Color.Lerp(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.88f, 0.55f), Random.value);
                rect.sizeDelta = Vector2.one * size;
            }

            public void Update(Vector2 shift)
            {
                float age = Time.unscaledTime - born;
                if (age > life)
                {
                    Restart();
                    age = 0f;
                }
                float wave = Mathf.Sin(age * 1.3f + size) * 18f;
                rect.anchoredPosition = place + speed * age + Vector2.right * wave + shift * (size / 17f);
                Color color = image.color;
                color.a = Mathf.Sin(age / life * Mathf.PI) * (0.75f + 0.25f * Mathf.Sin(age * 7f + size));
                image.color = color;
            }
        }
    }
}
