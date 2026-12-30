using CityGame.Characters.Body;
using CityGame.Crime;
using CityGame.Crime.Scene;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The shapes of weapons and tools, and what the own hand does with a punch, a stroke, a throw and reloading.</summary>
    public sealed partial class HeldModel
    {
        private static readonly Vector3 Rest = new Vector3(0.27f, -0.22f, 0.58f);

        private FistModel fists;
        private float blow = 1f;
        private BlowKind blowKind;

        /// <summary>A punch, a stroke, a throw or reloading: everybody hears it, the player sees the own hand.</summary>
        public void Blow(BlowKind kind)
        {
            blowKind = kind;
            blow = 0f;
            if (!Ready)
            {
                return;
            }
            Sound(LifeSounds.Get(kind == BlowKind.Reload ? "reload" : "stroke"), kind == BlowKind.Reload ? 0.6f : 0.4f);
            if (owner.IsOwner && kind == BlowKind.Punch)
            {
                Fists()?.Punch(owner.Status.item != 0);
            }
        }

        private FistModel Fists()
        {
            if (fists == null)
            {
                Camera eye = owner.GetComponentInChildren<Camera>(true);
                fists = eye != null ? new FistModel(eye.transform) : null;
            }
            return fists;
        }

        private void TickBlow()
        {
            if (!owner.IsOwner)
            {
                return;
            }
            bool blocks = owner.Status.Has(LifeStatus.BlockFlag);
            if (blocks || fists != null)
            {
                Fists()?.Tick(Time.deltaTime, blocks);
            }
            if (blow >= 1f || hand == null)
            {
                return;
            }
            blow = Mathf.Min(1f, blow + Time.deltaTime / (blowKind == BlowKind.Reload ? 1.3f : 0.36f));
            float much = Mathf.Sin(blow * Mathf.PI);
            Vector3 to = blowKind == BlowKind.Reload ? new Vector3(-0.06f, -0.16f, -0.08f) : blowKind == BlowKind.Stab ? new Vector3(-0.12f, 0.06f, 0.3f) : new Vector3(-0.2f, 0.12f, 0.12f);
            Quaternion turn = blowKind == BlowKind.Reload ? Quaternion.Euler(-34f, 30f, 24f) : blowKind == BlowKind.Stab ? Quaternion.identity : Quaternion.Euler(Mathf.Lerp(-80f, 70f, blow), -30f, 0f);
            if (blowKind == BlowKind.Punch)
            {
                to = Vector3.zero;
                turn = Quaternion.identity;
            }
            hand.transform.localPosition = Rest + to * much;
            hand.transform.localRotation = Quaternion.Slerp(Quaternion.Euler(0f, -4f, 0f), turn, much);
        }

        private static void WeaponShape(BodyMeshKit kit, string icon, Color32 c, Color32 dark, Color32 light)
        {
            Color32 steel = new Color32(150, 156, 162, 255);
            Color32 black = new Color32(38, 40, 44, 255);
            switch (icon)
            {
                case "knife":
                    kit.Box(new Vector3(0f, 0f, -0.01f), new Vector3(0.024f, 0.032f, 0.12f), dark);
                    kit.Box(new Vector3(0f, 0.004f, 0.13f), new Vector3(0.005f, 0.03f, 0.17f), steel);
                    kit.Box(new Vector3(0f, 0.01f, 0.225f), new Vector3(0.004f, 0.016f, 0.03f), light);
                    break;
                case "bat":
                    kit.Tapered(new Vector3(0f, -0.06f, 0.02f), Vector2.one * 0.018f, new Vector3(0f, 0.16f, 0.08f), Vector2.one * 0.017f, dark);
                    kit.Tapered(new Vector3(0f, 0.16f, 0.08f), Vector2.one * 0.018f, new Vector3(0f, 0.7f, 0.22f), Vector2.one * 0.036f, c);
                    break;
                case "crowbar":
                    kit.Box(new Vector3(0f, 0.22f, 0.02f), new Vector3(0.024f, 0.58f, 0.024f), c);
                    kit.Box(new Vector3(0f, 0.52f, 0.06f), new Vector3(0.026f, 0.026f, 0.11f), c);
                    kit.Box(new Vector3(0f, 0.49f, 0.115f), new Vector3(0.034f, 0.06f, 0.014f), dark);
                    break;
                case "hammer":
                    kit.Box(new Vector3(0f, 0.09f, 0f), new Vector3(0.026f, 0.32f, 0.03f), new Color32(168, 126, 78, 255));
                    kit.Box(new Vector3(0f, 0.27f, 0.015f), new Vector3(0.036f, 0.04f, 0.14f), c);
                    break;
                case "rope":
                    for (int i = 0; i < 8; i++)
                    {
                        kit.Box(Quaternion.Euler(0f, i * 45f, 0f) * new Vector3(0f, 0f, 0.075f), new Vector3(0.07f, 0.05f, 0.024f), Quaternion.Euler(0f, i * 45f, 0f), i % 2 == 0 ? c : dark);
                    }
                    break;
                case "gloves":
                    for (int s = -1; s <= 1; s += 2)
                    {
                        kit.Box(new Vector3(s * 0.045f, 0f, 0f), new Vector3(0.075f, 0.02f, 0.1f), c);
                        kit.Box(new Vector3(s * 0.045f, 0f, 0.075f), new Vector3(0.07f, 0.018f, 0.06f), dark);
                    }
                    break;
                case "drill":
                    kit.Box(new Vector3(0f, 0.06f, 0.05f), new Vector3(0.09f, 0.11f, 0.3f), c);
                    kit.Box(new Vector3(0f, -0.05f, -0.02f), new Vector3(0.04f, 0.14f, 0.06f), dark);
                    kit.Box(new Vector3(0f, 0.06f, 0.28f), new Vector3(0.02f, 0.02f, 0.18f), steel);
                    kit.Box(new Vector3(0f, -0.13f, -0.01f), new Vector3(0.085f, 0.05f, 0.11f), black);
                    break;
                case "shotgun":
                    // One tube over another, a wooden slide and a thick straight stock.
                    kit.Box(new Vector3(0f, 0.055f, 0.38f), new Vector3(0.028f, 0.028f, 0.62f), black);
                    kit.Box(new Vector3(0f, 0.02f, 0.33f), new Vector3(0.026f, 0.026f, 0.5f), dark);
                    kit.Box(new Vector3(0f, 0.018f, 0.36f), new Vector3(0.05f, 0.042f, 0.17f), c);
                    kit.Box(new Vector3(0f, 0.04f, 0.03f), new Vector3(0.044f, 0.075f, 0.2f), black);
                    kit.Box(new Vector3(0f, 0f, -0.18f), new Vector3(0.042f, 0.1f, 0.26f), Quaternion.Euler(12f, 0f, 0f), c);
                    break;
                case "rifle":
                    // Long and slim, a wooden body along the whole barrel and a small sight.
                    kit.Box(new Vector3(0f, 0.06f, 0.48f), new Vector3(0.02f, 0.02f, 0.72f), black);
                    kit.Box(new Vector3(0f, 0.032f, 0.2f), new Vector3(0.044f, 0.045f, 0.5f), c);
                    kit.Box(new Vector3(0f, 0.005f, -0.2f), new Vector3(0.04f, 0.095f, 0.3f), Quaternion.Euler(10f, 0f, 0f), c);
                    kit.Box(new Vector3(0f, 0.115f, 0.06f), new Vector3(0.034f, 0.034f, 0.2f), black);
                    kit.Box(new Vector3(0.035f, 0.055f, 0.0f), new Vector3(0.05f, 0.014f, 0.014f), steel);
                    break;
                case "carbine":
                    // Our own: a sloped body with a hole in the stock, a slanted straight magazine and a rounded guard.
                    kit.Box(new Vector3(0f, 0.05f, 0.05f), new Vector3(0.042f, 0.075f, 0.24f), c);
                    kit.Box(new Vector3(0f, 0.055f, 0.28f), new Vector3(0.05f, 0.052f, 0.24f), dark);
                    kit.Box(new Vector3(0f, 0.058f, 0.47f), new Vector3(0.018f, 0.018f, 0.18f), black);
                    kit.Box(new Vector3(0f, 0.058f, 0.57f), new Vector3(0.03f, 0.03f, 0.05f), black);
                    kit.Box(new Vector3(0f, -0.045f, 0.11f), new Vector3(0.026f, 0.15f, 0.055f), Quaternion.Euler(-14f, 0f, 0f), black);
                    kit.Box(new Vector3(0f, -0.03f, -0.035f), new Vector3(0.03f, 0.1f, 0.04f), Quaternion.Euler(16f, 0f, 0f), black);
                    kit.Box(new Vector3(0f, 0.07f, -0.17f), new Vector3(0.03f, 0.022f, 0.22f), dark);
                    kit.Box(new Vector3(0f, -0.005f, -0.17f), new Vector3(0.03f, 0.022f, 0.2f), Quaternion.Euler(-14f, 0f, 0f), dark);
                    kit.Box(new Vector3(0f, 0.03f, -0.28f), new Vector3(0.034f, 0.13f, 0.024f), black);
                    kit.Box(new Vector3(0f, 0.115f, 0.03f), new Vector3(0.03f, 0.04f, 0.07f), black);
                    break;
                default:
                    for (int i = 0; i < 4; i++)
                    {
                        kit.Box(new Vector3(-0.045f + i * 0.03f, 0f, 0f), new Vector3(0.022f, 0.05f, 0.022f), c);
                        kit.Box(new Vector3(-0.045f + i * 0.03f, -0.028f, 0f), new Vector3(0.024f, 0.012f, 0.024f), new Color32(196, 164, 80, 255));
                    }
                    break;
            }
        }
    }
}
