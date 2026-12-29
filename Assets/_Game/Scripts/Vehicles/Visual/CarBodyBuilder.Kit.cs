using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What a garage can hang on a car: spoilers, a splitter under the nose and side skirts. Low and coarse enough to stay cheap.</summary>
    public sealed partial class CarBodyBuilder
    {
        private void Kit()
        {
            int spoiler = s.tuned[TuningPart.Spoiler];
            if (spoiler == 1)
            {
                Lip();
            }
            else if (spoiler > 1 || s.spoiler)
            {
                Wing(spoiler == 3);
            }
            if (s.tuned[TuningPart.Splitter] != 0)
            {
                Splitter();
            }
            if (s.tuned[TuningPart.Skirts] != 0)
            {
                Skirts();
            }
        }

        /// <summary>Cars without a boot lid carry it at the edge of the roof.</summary>
        private bool HighTail => s.shape == VehicleShape.Hatchback || s.shape == VehicleShape.Estate || s.shape == VehicleShape.Suv;

        /// <summary>A small edge that turns the air up.</summary>
        private void Lip()
        {
            float y = HighTail ? s.roofY - 0.015f : c.tailY;
            float back = HighTail ? s.roofRearZ - 0.14f : -s.halfLength + 0.05f;
            float x = HighTail ? s.halfWidth - s.cabinInset - 0.1f : s.halfWidth - 0.2f;
            b.SetPart(VehicleLooseParts.Boot);
            b.Hexahedron(new Vector3(-x, y - 0.02f, back), new Vector3(x, y - 0.02f, back), new Vector3(x, y - 0.02f, back + 0.17f), new Vector3(-x, y - 0.02f, back + 0.17f),
                new Vector3(-x + 0.03f, y + 0.055f, back - 0.02f), new Vector3(x - 0.03f, y + 0.055f, back - 0.02f), new Vector3(x, y + 0.005f, back + 0.17f), new Vector3(-x, y + 0.005f, back + 0.17f), paint);
            b.SetPart(-1);
        }

        private void Wing(bool big)
        {
            float y = HighTail ? s.roofY - 0.06f : c.tailY;
            float back = HighTail ? s.roofRearZ - 0.2f : -s.halfLength + (big ? -0.04f : 0.06f);
            float x = HighTail ? s.halfWidth - s.cabinInset - 0.06f : s.halfWidth - (big ? 0.06f : 0.17f);
            float up = big ? 0.3f : 0.16f;
            float deep = big ? 0.34f : 0.26f;
            b.SetPart(VehicleLooseParts.Boot);
            b.Hexahedron(new Vector3(-x, y + up, back), new Vector3(x, y + up, back), new Vector3(x, y + up - 0.02f, back + deep), new Vector3(-x, y + up - 0.02f, back + deep),
                new Vector3(-x, y + up + 0.03f, back), new Vector3(x, y + up + 0.03f, back), new Vector3(x, y + up, back + deep), new Vector3(-x, y + up, back + deep), Trim);
            for (int side = -1; side <= 1 && detail != CarDetail.Far; side += 2)
            {
                float a = side * (x - (big ? 0.3f : 0.22f));
                b.Box(new Vector3(a - 0.015f, y - 0.03f, back + 0.1f), new Vector3(a + 0.015f, y + up - 0.005f, back + 0.2f), Trim);
                float end = side * x;
                float fin = big ? 0.12f : 0.06f;
                b.Box(new Vector3(end - 0.008f, y + up - fin, back - 0.01f), new Vector3(end + 0.008f, y + up + 0.05f, back + deep + 0.01f), Trim);
            }
            b.SetPart(-1);
        }

        /// <summary>A flat blade that follows the round nose.</summary>
        private void Splitter()
        {
            int pieces = High ? 12 : detail == CarDetail.Far ? 2 : 6;
            float y = s.bottomY - 0.015f;
            Vector3 thick = new Vector3(0f, -0.018f, 0f);
            b.SetPart(VehicleLooseParts.FrontBumper);
            for (int i = 0; i < pieces; i++)
            {
                Vector3 a = Edge(Mathf.Lerp(-0.92f, 0.92f, i / (float)pieces), y);
                Vector3 e = Edge(Mathf.Lerp(-0.92f, 0.92f, (i + 1) / (float)pieces), y);
                Vector3 back = new Vector3(0f, 0f, -0.22f);
                b.Face(a, e, e + back, a + back, Vector3.up, Trim);
                b.Face(a + thick, e + thick, e, a, Vector3.forward, Trim);
                b.Face(a + thick, e + thick, e + back + thick, a + back + thick, Vector3.down, Trim);
            }
            b.SetPart(-1);
        }

        private Vector3 Edge(float f, float y)
        {
            Vector3 p = c.End(1, f, 0.03f);
            return new Vector3(p.x, y, p.z + 0.07f);
        }

        private void Skirts()
        {
            float from = s.rearAxleZ + c.archRadius + 0.03f;
            float to = s.frontAxleZ - c.archRadius - 0.03f;
            float y = s.bottomY;
            for (int side = -1; side <= 1; side += 2)
            {
                float inner = side * (s.halfWidth - 0.1f);
                float outer = side * (s.halfWidth + 0.012f);
                b.Box(new Vector3(Mathf.Min(inner, outer), y - 0.05f, from), new Vector3(Mathf.Max(inner, outer), y + 0.045f, to), Trim);
            }
        }
    }
}
