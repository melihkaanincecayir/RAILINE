// RAILINE harita çizimi ve tren/hat görselleştirme metotları.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Railine
{
    public partial class RailineView
    {
        // ---- GL ilkelleri (üçgen toplu çizim) ----
        Material mat;
        bool glOn;
        bool glMatrixPushed;
        bool glPrimitiveBegun;

        void GlBegin()
        {
            if (glMatrixPushed || glPrimitiveBegun)
                GlEnd();

            if (mat == null)
            {
                var sh = Shader.Find("Hidden/Internal-Colored");
                if (sh == null) throw new InvalidOperationException("Hidden/Internal-Colored shader bulunamadı.");
                mat = new Material(sh); mat.hideFlags = HideFlags.HideAndDontSave;
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                mat.SetInt("_ZWrite", 0);
            }

            mat.SetPass(0);
            GL.PushMatrix();
            glMatrixPushed = true;
            try
            {
                GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
                GL.Begin(GL.TRIANGLES);
                glPrimitiveBegun = true;
                glOn = true;
            }
            catch
            {
                GlEnd();
                throw;
            }
        }

        void GlEnd()
        {
            glOn = false;
            if (glPrimitiveBegun)
            {
                glPrimitiveBegun = false;
                try { GL.End(); }
                finally
                {
                    if (glMatrixPushed)
                    {
                        glMatrixPushed = false;
                        GL.PopMatrix();
                    }
                }
            }
            else if (glMatrixPushed)
            {
                glMatrixPushed = false;
                GL.PopMatrix();
            }
        }
        void V(Vector2 p, Color c) { GL.Color(c); GL.Vertex3(p.x, p.y, 0); }
        void Tri(Vector2 a, Vector2 b, Vector2 c, Color col) { V(a, col); V(b, col); V(c, col); }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col) { Tri(a, b, c, col); Tri(a, c, d, col); }
        void FillRect(float x, float y, float w, float h, Color c) { Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), c); }
        void Seg(Vector2 a, Vector2 b, float w, Color c)
        {
            if (drawingTrain) w *= trainVisualScale;
            Vector2 d = b - a; float l = d.magnitude; if (l < 1e-4f) return;
            Vector2 n = new Vector2(-d.y, d.x) / l * (w * .5f);
            Quad(a + n, b + n, b - n, a - n, c);
        }
        void Disc(Vector2 c, float r, Color col, int n = 18)
        {
            if (drawingTrain) r *= trainVisualScale;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * 6.2832f / n, a1 = (i + 1) * 6.2832f / n;
                Tri(c, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, col);
            }
        }
        void Arc(Vector2 c, float r, float a0, float a1, float w, Color col)
        {
            int n = Mathf.Max(4, (int)(Mathf.Abs(a1 - a0) / 6.2832f * 28));
            Vector2 prev = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r;
            for (int i = 1; i <= n; i++)
            {
                float a = a0 + (a1 - a0) * i / n; Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                Seg(prev, p, w, col); prev = p;
            }
        }
        void Ring(Vector2 c, float r, float w, Color col) { Arc(c, r, 0, 6.2832f, w, col); }
        void RotQuad(Vector2 c, float ang, float L, float H, Color col)
        {
            if (drawingTrain) { L *= trainVisualScale; H *= trainVisualScale; }
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            Func<float, float, Vector2> t = (x, y) => new Vector2(c.x + x * ca - y * sa, c.y + x * sa + y * ca);
            Quad(t(-L / 2, -H / 2), t(L / 2, -H / 2), t(L / 2, H / 2), t(-L / 2, H / 2), col);
        }

        Vector2 TrainPoint(Vector2 center, float angle, float along, float side)
        {
            if (drawingTrain) { along *= trainVisualScale; side *= trainVisualScale; }
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            return center + new Vector2(along * cs - side * sn, along * sn + side * cs);
        }

        // ---- Tren setleri: yük, buharlı ve yüksek hızlı ----
        void DrawTrainWheel(Vector2 origin, float angle, float along, float side, float radius)
        {
            Vector2 p = TrainPoint(origin, angle, along, side);
            Disc(p, radius, C("#172434"), 12);
            Disc(p, radius * .52f, C("#b9c8d8"), 10);
            Disc(p, radius * .2f, C("#41566b"), 8);
        }

        void DrawTrainLink(Vector2 origin, float angle, float from, float to)
        {
            Seg(TrainPoint(origin, angle, from, 0), TrainPoint(origin, angle, to, 0),
                2.1f, C("#aab9c9"));
            Disc(TrainPoint(origin, angle, (from + to) * .5f, 0), 1.35f, C("#34485d"), 8);
        }

        void DrawFreightEngine(Vector2 center, float angle, Color paint)
        {
            Color chassis = C("#202d3b");
            Color rim = C("#e4ebf1");
            float h = 10f;
            RotQuad(TrainPoint(center, angle, 0, 4.9f), angle, 23f, 2.2f, chassis);

            // Üç akslı dizel yük lokomotifi.
            DrawTrainWheel(center, angle, -7f, 5.5f, 3.5f);
            DrawTrainWheel(center, angle, 0f, 5.5f, 3.5f);
            DrawTrainWheel(center, angle, 7f, 5.5f, 3.5f);

            // Ana motor gövdesi ve uzun kaput.
            RotQuad(center, angle, 21f, 8.8f, rim);
            RotQuad(TrainPoint(center, angle, 1.2f, -.15f), angle, 17.5f, 7.1f, paint);
            RotQuad(TrainPoint(center, angle, 1.8f, -1.7f), angle, 11f, 1.1f,
                Color.Lerp(paint, Color.white, .3f));

            // Arka sürücü kabini, ön ızgara ve farlar.
            RotQuad(TrainPoint(center, angle, -6.1f, -4.6f), angle, 6.8f, 5.8f,
                Color.Lerp(paint, Color.white, .18f));
            RotQuad(TrainPoint(center, angle, -6.1f, -4.9f), angle, 3.8f, 3.3f,
                C("#bde9f6"));
            RotQuad(TrainPoint(center, angle, 9.8f, -.2f), angle, 1.3f, 5.5f, chassis);
            Disc(TrainPoint(center, angle, 11.5f, 0), 1.8f, C("#fff0b6"), 10);
        }

        void DrawFreightWagon(Vector2 origin, float angle, float offset, int wagonIndex)
        {
            Vector2 c = TrainPoint(origin, angle, offset, 0);
            Color chassis = C("#202d3b");
            Color rim = C("#dce5ed");
            Color[] cargo = { C("#9a5a25"), C("#586a7e"), C("#b38a32") };
            Color load = cargo[wagonIndex % cargo.Length];
            const float l = 17.5f, h = 9f;

            // Vagon platformu, tamponlar ve iki teker takımı.
            RotQuad(TrainPoint(c, angle, 0, 4.7f), angle, l + 2f, 1.8f, chassis);
            DrawTrainWheel(c, angle, -5.8f, 5.1f, 2.9f);
            DrawTrainWheel(c, angle, 5.8f, 5.1f, 2.9f);

            // Ayrı yük konteyneri: belirgin çerçeve ve renkli gövde.
            RotQuad(c, angle, l, h, rim);
            RotQuad(TrainPoint(c, angle, 0, -.4f), angle, l - 2f, h - 2f, load);
            RotQuad(TrainPoint(c, angle, 0, -4.1f), angle, l - 3f, 1.1f,
                Color.Lerp(load, Color.white, .28f));

            // Konteyner olukları.
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 2.65f;
                Seg(TrainPoint(c, angle, x, -3.15f), TrainPoint(c, angle, x, 2.8f),
                    .75f, Color.Lerp(load, Color.black, .28f));
            }
            // Yan yük kilitleri.
            foreach (float x in new[] { -6.5f, 6.5f })
                Disc(TrainPoint(c, angle, x, 4.1f), .8f, rim, 8);
        }

        void DrawFreightTrain(Vector2 center, float angle, Color paint)
        {
            // Lokomotif önde, arkasında birbirinden ayrılmış üç yük vagonu.
            DrawFreightWagon(center, angle, -26f, 0);
            DrawFreightWagon(center, angle, -47f, 1);
            DrawFreightWagon(center, angle, -68f, 2);
            DrawTrainLink(center, angle, -12f, -17f);
            DrawTrainLink(center, angle, -34.8f, -38.2f);
            DrawTrainLink(center, angle, -55.8f, -59.2f);
            DrawFreightEngine(center, angle, paint);
        }

        void DrawPassengerCoach(Vector2 origin, float angle, float offset, Color stripe, bool tourist)
        {
            Vector2 c = TrainPoint(origin, angle, offset, 0);
            Color rim = C("#edf3f8");
            Color body = C("#d8e1e9");
            Color glass = tourist ? C("#a5e4f5") : C("#28465c");
            const float l = 19f, h = 8.5f;

            RotQuad(TrainPoint(c, angle, 0, 4.4f), angle, l + 1f, 1.8f, C("#26384b"));
            DrawTrainWheel(c, angle, -6f, 4.9f, 2.8f);
            DrawTrainWheel(c, angle, 6f, 4.9f, 2.8f);

            RotQuad(c, angle, l, h, rim);
            RotQuad(c, angle, l - 1.7f, h - 1.6f, body);
            RotQuad(TrainPoint(c, angle, 0, 2.3f), angle, l - 2f, 1.5f, stripe);

            for (int i = -2; i <= 2; i++)
                RotQuad(TrainPoint(c, angle, i * 3.1f, -.6f), angle, 2.3f, 3.0f, glass);
        }

        void DrawSteamLocomotive(Vector2 center, float angle, Color paint)
        {
            Color chassis = C("#242a34");
            Color boiler = Color.Lerp(paint, C("#7c1d2b"), .38f);

            // Şasi ve üç büyük tahrik tekerleği.
            RotQuad(TrainPoint(center, angle, -1f, 4.6f), angle, 24f, 2.2f, chassis);
            DrawTrainWheel(center, angle, -7f, 5.1f, 4.1f);
            DrawTrainWheel(center, angle, 0f, 5.1f, 4.1f);
            DrawTrainWheel(center, angle, 7f, 5.1f, 4.1f);
            Seg(TrainPoint(center, angle, -7f, 5.1f), TrainPoint(center, angle, 7f, 5.1f),
                1.4f, C("#e5a0a6"));

            // Kazan, duman sandığı ve ön tampon.
            RotQuad(center, angle, 15f, 6.4f, C("#f0d8cb"));
            RotQuad(TrainPoint(center, angle, .7f, 0), angle, 13.5f, 5f, boiler);
            Disc(TrainPoint(center, angle, -6f, 0), 2.5f, boiler, 12);
            Disc(TrainPoint(center, angle, 7.2f, 0), 2.5f, boiler, 12);
            RotQuad(TrainPoint(center, angle, 9.1f, 1f), angle, 3.2f, 6.5f, chassis);

            // Sürücü kabini ve penceresi.
            RotQuad(TrainPoint(center, angle, -7.2f, -3.2f), angle, 7.2f, 7f, paint);
            RotQuad(TrainPoint(center, angle, -7.2f, -4.7f), angle, 4.2f, 3.2f,
                C("#bde9f6"));

            // Baca ve parlak ön far.
            RotQuad(TrainPoint(center, angle, 5.3f, -4.8f), angle, 3.1f, 4.2f, C("#252b35"));
            RotQuad(TrainPoint(center, angle, 5.3f, -6.5f), angle, 4.3f, 1.1f, C("#d8e0e8"));
            Disc(TrainPoint(center, angle, 11.3f, 0), 1.8f, C("#fff0b6"), 10);

            // Bacadan çıkan, büyüyüp dağılan üç ayrı buhar bulutu.
            Vector2 chimney = TrainPoint(center, angle, 5.3f, -7.2f);
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < 3; i++)
            {
                float phase = Mathf.Repeat(now * 1.12f + i * .34f, 1f);
                float rise = 2.5f + phase * 12f;
                float drift = -phase * 3.5f + i * .7f;
                Vector2 puff = chimney + new Vector2(drift, -rise) * (drawingTrain ? trainVisualScale : 1f);
                float radius = 1.25f + phase * 2.4f;
                float alpha = (1f - phase) * .62f;
                Color smoke = new Color(.78f, .86f, .94f, alpha);
                Disc(puff, radius, smoke, 12);
                Disc(puff + new Vector2(radius * .7f, -radius * .25f) * (drawingTrain ? trainVisualScale : 1f), radius * .62f,
                    new Color(.87f, .92f, .97f, alpha * .72f), 10);
            }
        }

        void DrawSteamTrain(Vector2 center, float angle, Color paint, bool tourist)
        {
            // Buharlı lokomotifin arkasında iki yolcu vagonu bulunur.
            DrawPassengerCoach(center, angle, -26f, paint, tourist);
            DrawPassengerCoach(center, angle, -48f, paint, tourist);
            DrawTrainLink(center, angle, -12f, -16f);
            DrawTrainLink(center, angle, -35.5f, -38.5f);
            DrawSteamLocomotive(center, angle, paint);
        }

        void DrawHighSpeedCar(Vector2 c, float angle, float length, Color stripe,
            bool frontNose, bool rearNose)
        {
            Color rim = C("#f4f8fc");
            Color shell = C("#dce7ef");
            Color glass = C("#173c56");
            const float h = 9.2f;

            RotQuad(TrainPoint(c, angle, 0, 4.5f), angle, length, 1.7f, C("#26384b"));
            DrawTrainWheel(c, angle, -length * .28f, 5f, 2.6f);
            DrawTrainWheel(c, angle, length * .28f, 5f, 2.6f);
            RotQuad(c, angle, length, h, rim);
            RotQuad(c, angle, length - 2f, h - 1.8f, shell);
            RotQuad(TrainPoint(c, angle, 0, 2.1f), angle, length - 2.4f, 1.6f, stripe);

            for (int i = -2; i <= 2; i++)
                RotQuad(TrainPoint(c, angle, i * 3.0f, -.8f), angle, 2.35f, 3.2f, glass);

            // Uç vagonlarda uzun, aerodinamik burun.
            if (frontNose)
            {
                Vector2 top = TrainPoint(c, angle, length * .42f, -h * .47f);
                Vector2 tip = TrainPoint(c, angle, length * .5f + 4f, 0);
                Vector2 bottom = TrainPoint(c, angle, length * .42f, h * .47f);
                Vector2 inner = TrainPoint(c, angle, length * .27f, 0);
                Quad(top, tip, bottom, inner, shell);
            }
            if (rearNose)
            {
                Vector2 top = TrainPoint(c, angle, -length * .42f, -h * .47f);
                Vector2 tip = TrainPoint(c, angle, -length * .5f - 4f, 0);
                Vector2 bottom = TrainPoint(c, angle, -length * .42f, h * .47f);
                Vector2 inner = TrainPoint(c, angle, -length * .27f, 0);
                Quad(top, tip, bottom, inner, shell);
            }
        }

        void DrawHighSpeedTrain(Vector2 center, float angle, Color paint)
        {
            // Beş parçalı, birbirine bağlı uzun hızlı tren seti.
            const float spacing = 21.5f, carLength = 20f;
            for (int i = -2; i <= 2; i++)
            {
                Vector2 car = TrainPoint(center, angle, i * spacing, 0);
                DrawHighSpeedCar(car, angle, carLength, paint, i == 2, i == -2);
                if (i < 2)
                    DrawTrainLink(center, angle, i * spacing + carLength * .5f,
                        (i + 1) * spacing - carLength * .5f);
            }
            // Öndeki beyaz far.
            Disc(TrainPoint(center, angle, spacing * 2f + 13.5f, 0),
                1.8f, C("#fff5c4"), 10);
        }

        // Elektrikli çoklu ünite: sürücü kabinli ön araç ve üç ayrı yolcu vagonu.
        void DrawElectricCar(Vector2 origin, float angle, float offset, Color paint, bool cab)
        {
            Vector2 c = TrainPoint(origin, angle, offset, 0);
            Color shell = C("#edf4fa"), body = C("#dce7ef"), glass = C("#173c56"), blue = C("#3b82f6");
            const float l = 20f, h = 9f;
            RotQuad(TrainPoint(c, angle, 0, 4.8f), angle, l + 1f, 1.8f, C("#26384b"));
            DrawTrainWheel(c, angle, -6f, 5.1f, 2.8f); DrawTrainWheel(c, angle, 6f, 5.1f, 2.8f);
            RotQuad(c, angle, l, h, shell); RotQuad(c, angle, l - 1.8f, h - 1.6f, body);
            RotQuad(TrainPoint(c, angle, 0, 2.5f), angle, l - 2f, 1.5f, blue);
            for (int i = -2; i <= 2; i++) RotQuad(TrainPoint(c, angle, i * 3.1f, -.7f), angle, 2.3f, 3.2f, glass);
            if (cab) { Disc(TrainPoint(c, angle, 9.3f, 0), 2.3f, shell, 12); RotQuad(TrainPoint(c, angle, 7.1f, -.4f), angle, 3.2f, 5.8f, glass); Disc(TrainPoint(c, angle, 10.5f, 0), 1.5f, C("#fff3bf"), 10); }
            Seg(TrainPoint(c, angle, -2.5f, -5.2f), TrainPoint(c, angle, 0, -8.1f), 1.1f, C("#aab8c8"));
            Seg(TrainPoint(c, angle, 0, -8.1f), TrainPoint(c, angle, 2.5f, -5.2f), 1.1f, C("#aab8c8"));
        }
        void DrawElectricConsist(Vector2 center, float angle, Color paint)
        {
            const float spacing = 22f;
            for (int i = -1; i <= 2; i++)
            {
                Vector2 car = TrainPoint(center, angle, i * spacing, 0);
                DrawElectricCar(car, angle, 0, paint, i == 2);
                if (i < 2) DrawTrainLink(center, angle, i * spacing + 10f, (i + 1) * spacing - 10f);
            }
        }

        // Dizel yolcu treninin arkasındaki üç ayrı yolcu vagonu.
        void DrawDieselConsist(Vector2 center, float angle, Color paint, bool tourist)
        {
            DrawPassengerCoach(center, angle, -25f, paint, tourist);
            DrawPassengerCoach(center, angle, -47f, paint, tourist);
            DrawPassengerCoach(center, angle, -69f, paint, tourist);
            DrawTrainLink(center, angle, -11.5f, -15.5f);
            DrawTrainLink(center, angle, -34.5f, -37.5f);
            DrawTrainLink(center, angle, -56.5f, -59.5f);
        }

        // Maglev vagonu: tekerlek yerine manyetik kaldırma alanı ve kılavuz kirişi.
        void DrawMaglevCar(Vector2 center, float angle, float length, Color paint,
            bool frontNose, bool rearNose)
        {
            const float h = 9.2f;
            Color shell = C("#f4f7fc");
            Color body = C("#dce7f1");
            Color glass = C("#102b4a");
            Color violet = C("#9b6cff");
            Color cyan = C("#61e7ff");

            Vector2 beamA = TrainPoint(center, angle, -length * .43f, 6.2f);
            Vector2 beamB = TrainPoint(center, angle, length * .43f, 6.2f);
            Seg(beamA, beamB, 5.2f, A(violet, .20f));
            Seg(beamA, beamB, 1.8f, A(cyan, .9f));

            foreach (float x in new[] { -length * .28f, length * .28f })
            {
                Vector2 magnet = TrainPoint(center, angle, x, 5.3f);
                RotQuad(magnet, angle, 4.8f, 2.2f, violet);
                Disc(magnet, 1.2f, C("#e1baff"), 10);
            }

            RotQuad(center, angle, length, h, shell);
            RotQuad(center, angle, length - 2.2f, h - 1.9f, body);
            RotQuad(TrainPoint(center, angle, 0, 2.2f), angle, length - 2.4f, 1.35f, paint);
            RotQuad(TrainPoint(center, angle, 0, -.45f), angle, length - 4.2f, 3.5f, glass);

            for (int i = -2; i <= 2; i++)
            {
                float x = i * 3.0f;
                Seg(TrainPoint(center, angle, x, -2.0f),
                    TrainPoint(center, angle, x, 1.1f), .55f, A(cyan, .8f));
            }

            Seg(TrainPoint(center, angle, -length * .38f, -4.2f),
                TrainPoint(center, angle, length * .38f, -4.2f), 1.1f, violet);
            Seg(TrainPoint(center, angle, -length * .36f, 4.25f),
                TrainPoint(center, angle, length * .36f, 4.25f), 1.1f, cyan);

            if (frontNose)
            {
                Vector2 top = TrainPoint(center, angle, length * .36f, -h * .47f);
                Vector2 tip = TrainPoint(center, angle, length * .5f + 6.5f, 0);
                Vector2 bottom = TrainPoint(center, angle, length * .36f, h * .47f);
                Vector2 inner = TrainPoint(center, angle, length * .20f, 0);
                Quad(top, tip, bottom, inner, shell);
                Seg(TrainPoint(center, angle, length * .39f, 0), tip, 1.4f, cyan);
                Disc(TrainPoint(center, angle, length * .5f + 3.7f, 0), 1.6f, C("#f6ffff"), 10);
            }
            if (rearNose)
            {
                Vector2 top = TrainPoint(center, angle, -length * .36f, -h * .47f);
                Vector2 tip = TrainPoint(center, angle, -length * .5f - 6.5f, 0);
                Vector2 bottom = TrainPoint(center, angle, -length * .36f, h * .47f);
                Vector2 inner = TrainPoint(center, angle, -length * .20f, 0);
                Quad(top, tip, bottom, inner, shell);
                Seg(TrainPoint(center, angle, -length * .39f, 0), tip, 1.1f, violet);
            }
        }

        void DrawMaglevTrain(Vector2 center, float angle, Color paint)
        {
            // Beş parçalı, tekerleksiz, manyetik olarak havada süzülen Maglev seti.
            const float spacing = 20.5f, carLength = 20f;
            for (int i = -2; i <= 2; i++)
            {
                Vector2 car = TrainPoint(center, angle, i * spacing, 0);
                DrawMaglevCar(car, angle, carLength, paint, i == 2, i == -2);
                if (i < 2)
                {
                    float from = i * spacing + carLength * .5f;
                    float to = (i + 1) * spacing - carLength * .5f;
                    DrawTrainLink(center, angle, from, to);
                    Seg(TrainPoint(center, angle, from, 5.8f),
                        TrainPoint(center, angle, to, 5.8f), 2.4f, A(C("#61e7ff"), .75f));
                }
            }
        }

        // Standart dizel/elektrikli lokomotif görünümü.
        void DrawTrainGlyph(Vector2 center, float angle, float length, Color paint, char kind, int typeIndex)
        {
            if (kind == 'f')
            {
                DrawFreightTrain(center, angle, paint);
                return;
            }
            if (typeIndex == 0)
            {
                DrawSteamTrain(center, angle, paint, kind == 't');
                return;
            }
            if (kind != 'f' && typeIndex == 4)
            {
                DrawMaglevTrain(center, angle, paint);
                return;
            }
            if (kind == 'p' && typeIndex == 3)
            {
                DrawHighSpeedTrain(center, angle, paint);
                return;
            }

            if (typeIndex == 1 && kind != 'f')
                DrawDieselConsist(center, angle, paint, kind == 't');
            if (typeIndex == 2 && kind == 'p') { DrawElectricConsist(center, angle, paint); return; }

            float h = 9f;
            float half = length * .5f;
            Color chassis = C("#26384b");
            Color window = kind == 't' ? C("#bcecff") : C("#14283a");
            Color rim = C("#f4f8fc");
            Color body = paint;

            foreach (float x in new[] { -length * .27f, length * .27f })
                DrawTrainWheel(center, angle, x, h * .48f, 2.1f);
            RotQuad(TrainPoint(center, angle, 0, h * .34f), angle, length * .72f, 1.8f, chassis);
            RotQuad(center, angle, length + 4f, h + 2f, rim);
            Disc(TrainPoint(center, angle, -half, 0), (h + 2f) * .5f, rim, 14);
            Disc(TrainPoint(center, angle, half, 0), (h + 2f) * .5f, rim, 14);
            RotQuad(center, angle, length, h - 1.2f, body);
            Disc(TrainPoint(center, angle, -half, 0), (h - 1.2f) * .5f, body, 14);
            Disc(TrainPoint(center, angle, half, 0), (h - 1.2f) * .5f, body, 14);

            float[] windows = length > 23f
                ? new[] { -length * .27f, -length * .08f, length * .11f }
                : new[] { -length * .2f, length * .12f };
            foreach (float x in windows)
                RotQuad(TrainPoint(center, angle, x, -.6f), angle, 3.6f, 3.1f, window);
            RotQuad(TrainPoint(center, angle, half * .62f, 0), angle, length * .16f,
                h * .78f, Color.Lerp(body, Color.white, .16f));
            Disc(TrainPoint(center, angle, half + 1.5f, 0), 1.35f, C("#fff2c2"), 10);
        }
        void Polyline(IList<Vector2> p, float w, Color c, bool closed = false)
        {
            for (int i = 1; i < p.Count; i++) Seg(p[i - 1], p[i], w, c);
            if (closed && p.Count > 2) Seg(p[p.Count - 1], p[0], w, c);
            if (w > 3f) for (int i = 1; i < p.Count - 1; i++) Disc(p[i], w * .5f, c, 8);
        }
        void Dashed(IList<Vector2> p, float dash, float gap, float w, Color c)
        {
            float need = 0; bool on = true; float left = dash;
            for (int i = 1; i < p.Count; i++)
            {
                Vector2 a = p[i - 1], b = p[i]; float L = (b - a).magnitude; if (L < 1e-4f) continue; Vector2 d = (b - a) / L; float pos = 0;
                while (pos < L)
                {
                    float step = Mathf.Min(left, L - pos);
                    if (on) Seg(a + d * pos, a + d * (pos + step), w, c);
                    pos += step; left -= step;
                    if (left <= 1e-5f) { on = !on; left = on ? dash : gap; }
                }
            }
            need = 0; if (need > 0) { }
        }

        // ---- Çokgen üçgenleme (kulak kesme), bir kez hesaplanır ----
        static int[] Triangulate(P2[] pts)
        {
            int n = pts.Length; var idx = new List<int>(); for (int i = 0; i < n; i++) idx.Add(i);
            double area = 0; for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += pts[i].X * pts[j].Y - pts[j].X * pts[i].Y; }
            bool ccw = area > 0; var res = new List<int>(); int guard = 0;
            Func<int, int, int, bool> convex = (a, b, c) =>
            {
                double cr = (pts[b].X - pts[a].X) * (pts[c].Y - pts[b].Y) - (pts[b].Y - pts[a].Y) * (pts[c].X - pts[b].X);
                return ccw ? cr > 0 : cr < 0;
            };
            while (idx.Count > 3 && guard++ < 20000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (!convex(a, b, c)) continue;
                    bool inside = false;
                    foreach (int q in idx)
                    {
                        if (q == a || q == b || q == c) continue;
                        if (PtInTri(pts[q], pts[a], pts[b], pts[c])) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add(a); res.Add(b); res.Add(c); idx.RemoveAt(i); cut = true; break;
                }
                if (!cut) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); idx.RemoveAt(1); }
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
            return res.ToArray();
        }
        static bool PtInTri(P2 p, P2 a, P2 b, P2 c)
        {
            double d1 = (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
            double d2 = (p.X - c.X) * (b.Y - c.Y) - (b.X - c.X) * (p.Y - c.Y);
            double d3 = (p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
        int[] outTri; int[][] seaTri;
        void FillWorldPoly(P2[] P, int[] tri, Color col)
        {
            for (int i = 0; i + 2 < tri.Length; i += 3)
                Tri(new Vector2(sx(P[tri[i]].X), sy(P[tri[i]].Y)), new Vector2(sx(P[tri[i + 1]].X), sy(P[tri[i + 1]].Y)), new Vector2(sx(P[tri[i + 2]].X), sy(P[tri[i + 2]].Y)), col);
        }
        List<Vector2> ScreenPoly(P2[] P) { var l = new List<Vector2>(P.Length); foreach (var q in P) l.Add(new Vector2(sx(q.X), sy(q.Y))); return l; }

        // ---- Ray geometrisi (ePoly/polyAt/pathPoly) ----
        class Poly { public Vector2[] p; public float[] c; public float L; }
        readonly Dictionary<int, Poly> epc = new Dictionary<int, Poly>();
        Poly EPoly(int i)
        {
            Poly cached; if (epc.TryGetValue(i, out cached)) return cached;
            var E = g.E; var D = g.D; var e = E[i];
            int lo = Math.Min(e.a, e.b), hi = Math.Max(e.a, e.b);
            var L0 = new List<int>(g.eidT[lo][hi]); var f = E[L0.Min()];
            var bs = new List<Vector2>(); bs.Add(new Vector2(sx(D[f.a].X), sy(D[f.a].Y)));
            foreach (var q in f.pts) bs.Add(new Vector2(sx(q.X), sy(q.Y)));
            bs.Add(new Vector2(sx(D[f.b].X), sy(D[f.b].Y)));
            var cum = new List<float> { 0 };
            for (int q = 1; q < bs.Count; q++) cum.Add(cum[q - 1] + (bs[q] - bs[q - 1]).magnitude);
            float Lt = cum[cum.Count - 1]; if (Lt <= 0) Lt = 1;
            float dx = bs[bs.Count - 1].x - bs[0].x, dy = bs[bs.Count - 1].y - bs[0].y, len = Mathf.Sqrt(dx * dx + dy * dy); if (len <= 0) len = 1;
            float sg = (Mathf.Abs(dy) <= Mathf.Abs(dx) && dx / len > 0) ? -1 : 1;
            L0 = L0.OrderBy(q => E[q].kl).ToList();
            float off = (L0.IndexOf(i) - (L0.Count - 1) / 2f) * 8f * Mathf.Pow((float)(k / k0), .45f) * sg;
            float R = Mathf.Min(40, Lt * .3f); int n = Mathf.Max(2, Mathf.CeilToInt(Lt / 5));
            var pts = new List<Vector2>(); int seg = 1;
            for (int q = 0; q <= n; q++)
            {
                float s = Lt * q / n;
                while (seg < cum.Count - 1 && cum[seg] < s) seg++;
                Vector2 a = bs[seg - 1], b = bs[seg]; float den = cum[seg] - cum[seg - 1]; if (den == 0) den = 1; float t = (s - cum[seg - 1]) / den;
                float tx = b.x - a.x, ty = b.y - a.y, tl = Mathf.Sqrt(tx * tx + ty * ty); if (tl <= 0) tl = 1; tx /= tl; ty /= tl;
                float u = Mathf.Min(1, Mathf.Min(s / R, (Lt - s) / R)), rp = u * u * (3 - 2 * u);
                pts.Add(new Vector2(a.x + (b.x - a.x) * t - ty * off * rp, a.y + (b.y - a.y) * t + tx * off * rp));
            }
            if (e.a != f.a) pts.Reverse();
            var c = new float[pts.Count]; for (int q = 1; q < pts.Count; q++) c[q] = c[q - 1] + (pts[q] - pts[q - 1]).magnitude;
            var r = new Poly { p = pts.ToArray(), c = c, L = c[c.Length - 1] > 0 ? c[c.Length - 1] : 1 };
            epc[i] = r; return r;
        }
        Vector3 PolyAt(int i, int from, double p)
        {
            var e = g.E[i]; var P = EPoly(i); double q = from == e.a ? p : 1 - p;
            float tg = (float)Math.Max(0, Math.Min(1, q)) * P.L; var c = P.c; int s = 1;
            while (s < c.Length - 1 && c[s] < tg) s++;
            Vector2 a = P.p[s - 1], b = P.p[s]; float den = c[s] - c[s - 1]; if (den == 0) den = 1; float t = (tg - c[s - 1]) / den;
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x); if (from != e.a) ang += Mathf.PI;
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, ang);
        }
        List<Vector2> PathTo(Poly P, float f)
        {
            var r = new List<Vector2>(); float t = f * P.L; r.Add(P.p[0]);
            for (int q = 1; q < P.p.Length; q++)
            {
                if (P.c[q] <= t) r.Add(P.p[q]);
                else { float den = P.c[q] - P.c[q - 1]; if (den == 0) den = 1; float s = (t - P.c[q - 1]) / den; r.Add(P.p[q - 1] + (P.p[q] - P.p[q - 1]) * s); break; }
            }
            return r;
        }
        Color KCol(Edge e) { return e.kl == 1 ? C("#e5484d") : e.kl == 2 ? C("#a855f7") : C(e.col ?? "#8b97a4"); }

        // ---- Etiketler ----
        struct Lbl { public string s; public float x, y; public int b; public float alpha; }
        readonly List<Lbl> lbls = new List<Lbl>();
        struct Pal { public Color sea, land, edge, rail, acc, gold, ink, lockc, hub; }
        Pal pal;
        void SetPal()
        {
            pal = dark ? new Pal { sea = C("#0a1826"), land = C("#183a36"), edge = C("#2f6b5f"), rail = C("#6b7f93"), acc = C("#7c98ff"), gold = C("#ffb02e"), ink = C("#e9f0f7"), lockc = C("#9bb0c4"), hub = C("#ffb02e") }
                       : new Pal { sea = C("#bfe0f2"), land = C("#dfeccf"), edge = C("#9bbf86"), rail = C("#8b97a4"), acc = C("#2b59ff"), gold = C("#c98400"), ink = C("#0b1b2b"), lockc = C("#7b8794"), hub = C("#e07a00") };
        }

        // Açık şehirlerin yolcu hedeflerini en kısa tamamlanmış güzergâhlara dağıtır.
        // Değer, bekleyen yolcular ile bir dakikalık tahmini yeni talebi birlikte dikkate alır.
        void RefreshDemandHeatmap()
        {
            demandHeatmapRefreshAt = Time.unscaledTime + 1.25f;
            int n = g.D.Count;
            edgePassengerDemand = new double[g.E.Count];
            demandHeatmapMax = 0;
            if (g.WTw == null || g.WTs == null) return;

            for (int origin = 0; origin < n; origin++)
            {
                if (g.lv[origin] <= 0 || g.WTs[origin] <= 0 ||
                    g.WTw[origin] == null || g.WTw[origin].Length != n)
                    continue;

                // Her kalkış şehri için Dijkstra ağacını bir kez hesapla.
                var distance = new double[n];
                var previous = new int[n];
                var previousEdge = new int[n];
                var visited = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    distance[i] = 1e9;
                    previous[i] = -1;
                    previousEdge[i] = -1;
                }
                distance[origin] = 0;

                for (int step = 0; step < n; step++)
                {
                    int u = -1;
                    for (int i = 0; i < n; i++)
                        if (!visited[i] && distance[i] < 1e9 &&
                            (u < 0 || distance[i] < distance[u]))
                            u = i;

                    if (u < 0) break;
                    visited[u] = true;

                    foreach (var adjacent in g.eidT[u])
                    {
                        int v = adjacent.Key;
                        if (v < 0 || v >= n || g.lv[v] <= 0) continue;

                        int bestEdge = -1;
                        double bestLength = double.MaxValue;
                        foreach (int edgeIndex in adjacent.Value)
                        {
                            if (edgeIndex < 0 || edgeIndex >= g.E.Count) continue;
                            var edge = g.E[edgeIndex];
                            if (edge.done && edge.km < bestLength)
                            {
                                bestLength = edge.km;
                                bestEdge = edgeIndex;
                            }
                        }

                        if (bestEdge < 0) continue;
                        double candidate = distance[u] + bestLength;
                        if (candidate < distance[v])
                        {
                            distance[v] = candidate;
                            previous[v] = u;
                            previousEdge[v] = bestEdge;
                        }
                    }
                }

                for (int destination = 0; destination < n; destination++)
                {
                    if (destination == origin || previous[destination] < 0) continue;
                    double destinationWeight = g.WTw[origin][destination];
                    if (destinationWeight <= 0) continue;

                    // Spawn() saniyelik üretimdir; 60 ile çarparak dakikalık
                    // tahmini talebe çeviriyoruz. Bekleyen kuyruk da yoğunluğa eklenir.
                    double demand = g.Spawn(origin) * destinationWeight / g.WTs[origin] * 60.0
                                  + g.wq[origin][destination];
                    if (demand <= 0) continue;

                    int current = destination, guard = 0;
                    while (current != origin && guard++ < n)
                    {
                        int edgeIndex = previousEdge[current];
                        int parent = previous[current];
                        if (edgeIndex < 0 || parent < 0) break;
                        edgePassengerDemand[edgeIndex] += demand;
                        current = parent;
                    }
                }
            }

            for (int i = 0; i < edgePassengerDemand.Length; i++)
                if (edgePassengerDemand[i] > demandHeatmapMax)
                    demandHeatmapMax = edgePassengerDemand[i];
        }

        Color DemandHeatColor(double demand)
        {
            double ratio = demandHeatmapMax > 0 ? demand / demandHeatmapMax : 0;
            if (ratio >= .70) return C("#ef4444"); // yüksek
            if (ratio >= .33) return C("#facc15"); // orta
            return C("#3b82f6");                   // düşük
        }

        void DrawDemandHeatmap()
        {
            if (edgePassengerDemand == null || demandHeatmapMax <= 0) return;
            int count = Math.Min(g.E.Count, edgePassengerDemand.Length);
            for (int i = 0; i < count; i++)
            {
                var edge = g.E[i];
                double demand = edgePassengerDemand[i];
                if (!edge.done || demand <= 0) continue;

                Color heat = DemandHeatColor(demand);
                var points = new List<Vector2>(EPoly(i).p);
                // Geniş, yarı saydam dış çizgi ve net iç çizgi uzaktan da ayırt edilir.
                Polyline(points, edge.kl > 0 ? 8f : 6.5f, A(heat, .28f));
                Polyline(points, edge.kl > 0 ? 4.8f : 3.4f, A(heat, .96f));
            }
        }

        // ---- Harita çizimi ----
        sealed class CachedWorldRing
        {
            public P2[] points;
            public int[] triangles;
            public double minX, minY, maxX, maxY;
        }
        readonly Dictionary<WorldMapRing, CachedWorldRing> worldRingCache = new Dictionary<WorldMapRing, CachedWorldRing>();
        readonly Dictionary<P2[], CachedWorldRing> activeOutlineCache = new Dictionary<P2[], CachedWorldRing>();

        static double SegmentDistanceSquared(P2 p, P2 a, P2 b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            if (dx == 0 && dy == 0) { dx = p.X - a.X; dy = p.Y - a.Y; return dx * dx + dy * dy; }
            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy);
            t = Math.Max(0, Math.Min(1, t));
            double x = a.X + t * dx, y = a.Y + t * dy;
            dx = p.X - x; dy = p.Y - y;
            return dx * dx + dy * dy;
        }

        static P2[] SimplifyWorldRing(P2[] source, int maxPoints)
        {
            if (source == null || source.Length <= 3) return source;
            maxPoints = Math.Max(3, maxPoints);
            double tolerance = .12;
            while (true)
            {
                double toleranceSq = tolerance * tolerance;
                // Önce yakın kıyı örneklerini doğrusal zamanda seyrekleştir.
                var reduced = new List<P2>(Math.Min(source.Length, maxPoints * 8));
                reduced.Add(source[0]);
                P2 last = source[0];
                for (int i = 1; i < source.Length - 1; i++)
                {
                    double dx = source[i].X - last.X, dy = source[i].Y - last.Y;
                    if (dx * dx + dy * dy >= toleranceSq)
                    {
                        reduced.Add(source[i]);
                        last = source[i];
                    }
                }
                if (source.Length > 1) reduced.Add(source[source.Length - 1]);
                P2[] points = reduced.ToArray();
                if (points.Length <= 3) return points;

                bool[] keep = new bool[points.Length];
                keep[0] = true; keep[points.Length - 1] = true;
                var stack = new Stack<int>();
                stack.Push(0); stack.Push(points.Length - 1);
                while (stack.Count > 0)
                {
                    int lastIndex = stack.Pop(), firstIndex = stack.Pop(), index = -1;
                    double maxDistance = toleranceSq;
                    for (int i = firstIndex + 1; i < lastIndex; i++)
                    {
                        double distance = SegmentDistanceSquared(points[i], points[firstIndex], points[lastIndex]);
                        if (distance > maxDistance) { maxDistance = distance; index = i; }
                    }
                    if (index >= 0)
                    {
                        keep[index] = true;
                        stack.Push(firstIndex); stack.Push(index);
                        stack.Push(index); stack.Push(lastIndex);
                    }
                }

                int count = 0;
                for (int i = 0; i < points.Length; i++) if (keep[i]) count++;
                if (count <= maxPoints)
                {
                    var result = new P2[count];
                    int at = 0;
                    for (int i = 0; i < points.Length; i++) if (keep[i]) result[at++] = points[i];
                    return result.Length >= 3 ? result : source;
                }

                if (tolerance >= 4.0)
                {
                    // Olağan dışı derecede gürültülü kıyı verisinde üçgenleme sınırını koru.
                    var capped = new P2[maxPoints];
                    for (int i = 0; i < maxPoints; i++)
                        capped[i] = points[(int)((long)i * (points.Length - 1) / (maxPoints - 1))];
                    return capped;
                }
                tolerance *= 1.7;
            }
        }

        CachedWorldRing GetCachedWorldRing(WorldMapRing ring)
        {
            CachedWorldRing cached;
            if (worldRingCache.TryGetValue(ring, out cached)) return cached;
            P2[] points = SimplifyWorldRing(ring.points, 350);
            cached = new CachedWorldRing { points = points };
            cached.minX = cached.maxX = points[0].X;
            cached.minY = cached.maxY = points[0].Y;
            for (int i = 1; i < points.Length; i++)
            {
                cached.minX = Math.Min(cached.minX, points[i].X);
                cached.maxX = Math.Max(cached.maxX, points[i].X);
                cached.minY = Math.Min(cached.minY, points[i].Y);
                cached.maxY = Math.Max(cached.maxY, points[i].Y);
            }
            worldRingCache[ring] = cached;
            return cached;
        }

        CachedWorldRing GetCachedActiveOutline(P2[] source)
        {
            CachedWorldRing cached;
            if (activeOutlineCache.TryGetValue(source, out cached)) return cached;
            P2[] points = SimplifyWorldRing(source, 2000);
            cached = new CachedWorldRing { points = points };
            cached.minX = cached.maxX = points[0].X;
            cached.minY = cached.maxY = points[0].Y;
            for (int i = 1; i < points.Length; i++)
            {
                cached.minX = Math.Min(cached.minX, points[i].X);
                cached.maxX = Math.Max(cached.maxX, points[i].X);
                cached.minY = Math.Min(cached.minY, points[i].Y);
                cached.maxY = Math.Max(cached.maxY, points[i].Y);
            }
            activeOutlineCache[source] = cached;
            return cached;
        }

        void DrawMapShapes(float t)
        {
            // Önce oyun örneğine ait etiket/rozet ve geometri önbelleklerini kur.
            // Böylece çizim sırasında kullanılan önbellek aynı karede sıfırlanmaz.
            EnsureWorldMapCache();
            float z = MapScale;
            var D = g.D; var E = g.E; var geo = g.geo; SetPal();
            var cachedOuter = GetCachedActiveOutline(geo.Out);
            if (outTri == null) { outTri = Triangulate(cachedOuter.points); seaTri = geo.Sea.Select(Triangulate).ToArray(); }
            FillRect(mapR.x, mapR.y, mapR.width, mapR.height, pal.sea);
            // Komşu ülkeler seçili ülkenin projeksiyonunda çizilir; sürükleyince görünürler.
            if (g.WorldMap != null && g.WorldMap.Count > 0)
            {
                foreach (var countryRing in g.WorldMap)
                {
                    if (countryRing == null || countryRing.points == null || countryRing.points.Length < 3) continue;
                    var cachedRing = GetCachedWorldRing(countryRing);
                    float minX = sx(cachedRing.minX), minY = sy(cachedRing.minY);
                    float maxX = sx(cachedRing.maxX), maxY = sy(cachedRing.maxY);
                    if (!mapR.Overlaps(Rect.MinMaxRect(Mathf.Min(minX, maxX), Mathf.Min(minY, maxY),
                        Mathf.Max(minX, maxX), Mathf.Max(minY, maxY)))) continue;
                    if (cachedRing.triangles == null) cachedRing.triangles = Triangulate(cachedRing.points);
                    Color neighborLand = dark ? C("#122a3a") : C("#d6e0e8");
                    FillWorldPoly(cachedRing.points, cachedRing.triangles, neighborLand);
                    Polyline(ScreenPoly(cachedRing.points), 1.35f, dark ? C("#496477") : C("#8999a8"), true);
                }
            }
            // Ana kara ve adalar ayrı ayrı doldurulur; kıyı çizgileri gerçek sınır verisini takip eder.
            if (geo.Outlines != null && geo.Outlines.Length > 0)
            {
                foreach (var landRing in geo.Outlines)
                {
                    if (landRing == null || landRing.Length < 3) continue;
                    var cachedLand = GetCachedActiveOutline(landRing);
                    if (cachedLand.triangles == null) cachedLand.triangles = Triangulate(cachedLand.points);
                    FillWorldPoly(cachedLand.points, cachedLand.triangles, pal.land);
                    Polyline(ScreenPoly(cachedLand.points), 2.2f, pal.edge, true);
                }
            }
            else
            {
                FillWorldPoly(cachedOuter.points, outTri, pal.land);
                Polyline(ScreenPoly(cachedOuter.points), 2f, pal.edge, true);
            }
            for (int s = 0; s < geo.Sea.Length; s++) { FillWorldPoly(geo.Sea[s], seaTri[s], pal.sea); Polyline(ScreenPoly(geo.Sea[s]), 1.2f, pal.edge, true); }
            foreach (var st in geo.Strait) Polyline(ScreenPoly(st), (float)Math.Max(2.5, 6 * k), pal.sea);

            epc.Clear(); double gm = g.Gm();
            for (int i = 0; i < E.Count; i++)
            {
                var e = E[i];
                if (!e.done) { DrawBuild(e, i, gm); continue; }
                var P = EPoly(i); var pl = new List<Vector2>(P.p);
                if (e.kl > 0 || (e.col != null && e.col != "#8b97a4")) Polyline(pl, 6f, dark ? C("#05101a") : C("#3b4b5c"));
                float w = e.kl > 0 ? 3f : 1.8f;
                bool internationalRail = !string.IsNullOrEmpty(D[e.a].countryId) && !string.IsNullOrEmpty(D[e.b].countryId) && D[e.a].countryId != D[e.b].countryId;
                Color rc = internationalRail ? C("#18a999") : e.kl > 0 ? KCol(e) : C(e.col ?? (dark ? "#6b7f93" : "#8b97a4"));
                if (e.seaCrossing)
                {
                    // Köprü/tünel hattı, normal uluslararası raydan daha belirgin çift katmanlı çizilir.
                    Polyline(pl, w + 3f, C("#071725"));
                    Polyline(pl, w + 1.2f, C("#d6a85b"));
                    Dashed(pl, 2f, 7f, 2.2f, C("#fff0c2"));
                }
                else
                {
                    Polyline(pl, w, rc);
                    Dashed(pl, 1.5f, 5f, w + 4f, A(rc, .6f));
                }
                if (e.el || e.HasEE)
                {
                    float f = e.el ? 1 : (float)Math.Max(0, Math.Min(1, (gm - e.eb) / (e.ee - e.eb)));
                    Dashed(PathTo(P, f), 2f, 6f, 1.6f, C("#facc15"));
                }
            }
            var hs = new HashSet<int>(); if (g.selE >= 0) hs.Add(g.selE);
            if (g.selT >= 0 && g.selT < g.trains.Count)
            {
                var tp = g.trains[g.selT].P;
                for (int q = 1; q < tp.Count; q++) { int kk = g.EAt(tp[q - 1], tp[q], g.ReqT(g.trains[g.selT])); if (kk >= 0) hs.Add(kk); }
            }
            foreach (int i in hs) if (i < E.Count && E[i].done) Polyline(new List<Vector2>(EPoly(i).p), 4f, C("#7aa2ff"));

            if (demandHeatmap) DrawDemandHeatmap();

            // trenler
            foreach (var tr in g.trains)
            {
                bool qq = tr.state == TState.Queue;
                int ia = qq ? tr.idx - tr.dir : tr.idx, ib = qq ? tr.idx : tr.idx + tr.dir;
                int ca = tr.P[Mathf.Clamp(ia, 0, tr.P.Count - 1)]; int cbi = ib >= 0 && ib < tr.P.Count ? tr.P[ib] : ca;
                var A_ = D[ca]; var B_ = D[cbi]; int ei = cbi != ca ? g.EAt(ca, cbi, g.ReqT(tr)) : -1;
                double p = tr.state == TState.Wait || tr.state == TState.Idle ? 0 : qq ? 1 : tr.p;
                float x, y, an;
                if (ei >= 0 && E[ei].done) { var pa = PolyAt(ei, ca, p); x = pa.x; y = pa.y; an = pa.z; }
                else { x = sx(A_.X + (B_.X - A_.X) * p); y = sy(A_.Y + (B_.Y - A_.Y) * p); an = Mathf.Atan2((float)(B_.Y - A_.Y), (float)(B_.X - A_.X)); }
                float L = tr.kind == 'f' ? 24f : tr.kind == 't' ? 25f : 22f + Mathf.Clamp(tr.ty, 0, 2);
                float smoothAngle = an;
                float previousAngle;
                if (visualTrainAngles.TryGetValue(tr, out previousAngle))
                {
                    float turnBlend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7.5f);
                    smoothAngle = Mathf.LerpAngle(previousAngle, an, turnBlend);
                }
                visualTrainAngles[tr] = smoothAngle;

                // Harita uzaktan görünürken trenler şehir simgelerinin önüne geçmesin.
                // Yakınlaştırıldıkça vagon ve lokomotif detayları kademeli olarak belirginleşir.
                bool oldDrawingTrain = drawingTrain;
                float oldTrainScale = trainVisualScale;
                drawingTrain = true;
                trainVisualScale = Mathf.Clamp(.30f + (MapScale - 1f) * .10f, .30f, 1f);
                try
                {
                    DrawTrainGlyph(new Vector2(x, y), smoothAngle, L, C(g.TY(tr).col), tr.kind, tr.ty);
                }
                finally
                {
                    drawingTrain = oldDrawingTrain;
                    trainVisualScale = oldTrainScale;
                }
                tr.sx = x; tr.sy = y;
            }
            // gece örtüsü
            {
                double h = (gm % 1440) / 60.0; double n = h < 5 ? 1 : h < 7 ? (7 - h) / 2 : h < 19 ? 0 : h < 21 ? (h - 19) / 2 : 1;
                if (n > 0) FillRect(mapR.x, mapR.y, mapR.width, mapR.height, new Color(6 / 255f, 14 / 255f, 40 / 255f, (float)(.5 * n)));
            }
            // şehirler
            lbls.Clear();
            var TSx = g.TS();
            var st2 = g.tu >= 0 && g.tu < TSx.Length ? TSx[g.tu] : null;
            for (int i = 0; i < D.Count; i++)
            {
                var d = D[i];
                if (!string.IsNullOrEmpty(d.countryId) && d.countryId != g.CountryId && !IsCountryUnlocked(d.countryId)) continue;
                float x = sx(d.X), y = sy(d.Y), r = (d.h ? 8 : 4.5f) * z; bool u = g.lv[i] > 0;
                if (u) { float f = Mathf.Min(1, (float)(g.w[i] / g.Cap(i))); if (f > 0) Arc(new Vector2(x, y), r + 4 * z, -Mathf.PI / 2, -Mathf.PI / 2 + 6.283f * f, 2.5f * z, pal.acc); }
                Vector2 c = new Vector2(x, y);
                if (u)
                {
                    Color fill = d.h ? pal.hub : pal.acc;
                    if (d.h) { FillRect(x - r - 1.5f * z, y - r - 1.5f * z, 2 * r + 3 * z, 2 * r + 3 * z, Color.white); FillRect(x - r, y - r, 2 * r, 2 * r, fill); }
                    else { Disc(c, r + 1.5f * z, Color.white); Disc(c, r, fill); }
                }
                else
                {
                    Color bg = dark ? C("#0b1824") : C("#f4f6f9");
                    if (d.h) { FillRect(x - r - 1.5f * z, y - r - 1.5f * z, 2 * r + 3 * z, 2 * r + 3 * z, pal.lockc); FillRect(x - r + .5f * z, y - r + .5f * z, 2 * r - z, 2 * r - z, bg); }
                    else { Disc(c, r + 1.5f * z, pal.lockc); Disc(c, r - .3f * z, bg); }
                    float lx = x + r + 2 * z, ly = y - r - z; FillRect(lx - 3 * z, ly - z, 6 * z, 5 * z, pal.lockc); Arc(new Vector2(lx, ly - z), 2 * z, Mathf.PI, 6.283f, 1.3f * z, pal.lockc);
                }
                if (sel == i) Ring(c, r + (4 + Mathf.Sin(t * 4) * 1.5f) * z, 1.5f * z, pal.acc);
                if (dm && u) Ring(c, r + 4 * z, 1.5f * z, A(pal.acc, .5f));
            }
            // yeni ray önizleme
            if (dm && sel >= 0 && hasMp)
            {
                float tx = mp.x, ty = mp.y; int tj = -1; float bd = 22 * MapScale;
                for (int j = 0; j < D.Count; j++) if (g.lv[j] > 0 && j != sel) { float q = Mathf.Sqrt(Mathf.Pow(sx(D[j].X) - mp.x, 2) + Mathf.Pow(sy(D[j].Y) - mp.y, 2)); if (q < bd) { bd = q; tj = j; } }
                if (tj >= 0) { tx = sx(D[tj].X); ty = sy(D[tj].Y); }
                var pr = new List<Vector2> { new Vector2(sx(D[sel].X), sy(D[sel].Y)) };
                if (tj >= 0) foreach (var q in g.geo.LandPath(sel, tj).Pts) pr.Add(new Vector2(sx(q.X), sy(q.Y)));
                pr.Add(new Vector2(tx, ty));
                Polyline(pr, 3f, pal.acc); Dashed(pr, 1.5f, 5f, 7f, A(pal.acc, .7f));
                if (tj >= 0)
                {
                    List<int> L; bool has = g.eidT[sel].TryGetValue(tj, out L) && L.Any(ii => E[ii].kl == g.bt);
                    string txt = has ? "zaten var" : Game.Fmt(g.Rcost(sel, tj, g.bt)) + " · " + Game.FmtDur(g.Bdur(sel, tj, g.bt)) + (g.PathF(sel, tj, new[] { 0, 2, 3 }[g.bt]) != null ? " (dolaylı bağlı)" : "");
                    lbls.Add(new Lbl { s = txt, x = tx, y = ty + 26 * z, b = 2, alpha = 1 });
                }
                // Prototipte ray modunda görünen artı imleç.
                Color cross = dark ? C("#e9f0f7") : C("#0b1b2b");
                Seg(new Vector2(mp.x - 7, mp.y), new Vector2(mp.x + 7, mp.y), 1.2f, cross);
                Seg(new Vector2(mp.x, mp.y - 7), new Vector2(mp.x, mp.y + 7), 1.2f, cross);
            }
            // eğitim vurgusu
            if (st2 != null && st2.Length > 3 && !string.IsNullOrEmpty(st2[3]))
            {
                int targetCityIndex = g.Ix(st2[3]);
                if (targetCityIndex >= 0 && targetCityIndex < D.Count)
                {
                    var targetCity = D[targetCityIndex];
                    Ring(new Vector2(sx(targetCity.X), sy(targetCity.Y)), (18 + Mathf.Sin(t * 5) * 4) * z, 3f * z, C("#ff3b6b"));
                }
            }
        }

        static Vector2 RotateLocal(Vector2 p, float angle)
        {
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            return new Vector2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);
        }

        // HTML prototipindeki dRailWork(): ray traversleri, çift ray, baret ve
        // oyun zamanına bağlı sallanan kürek.
        void DrawRailWork(Vector2 center, float angle, double gameTime)
        {
            const float sc = 1.3f;
            Color wood = C("#7c4a1e");
            Color darkRail = C("#0f172a");
            Color lightRail = C("#e2e8f0");

            // Ahşap traversler
            foreach (float x in new[] { -8f, -2f, 4f, 10f })
            {
                Vector2 p = center + RotateLocal(new Vector2(x * sc, 0), angle);
                RotQuad(p, angle, 2.4f * sc, 12f * sc, wood);
            }

            // İki ray: koyu dış hat ve açık metal iç çizgi
            foreach (float y in new[] { -3.5f, 3.5f })
            {
                Vector2 p = center + RotateLocal(new Vector2(0, y * sc), angle);
                RotQuad(p, angle, 24f * sc, 4.2f * sc, darkRail);
                RotQuad(p, angle, 24f * sc, 2.2f * sc, lightRail);
            }

            // Sarı baret
            Vector2 hat = center + new Vector2(0, -14f * sc);
            const int arcSteps = 12;
            Vector2 left = hat + new Vector2(-6f * sc, 0);
            Vector2 prev = left;
            for (int i = 1; i <= arcSteps; i++)
            {
                float a = Mathf.PI - Mathf.PI * i / arcSteps;
                Vector2 next = hat + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (6f * sc);
                Tri(hat, prev, next, C("#facc15"));
                Seg(prev, next, 1.2f * sc, C("#92400e"));
                prev = next;
            }
            Seg(left, hat + new Vector2(6f * sc, 0), 1.2f * sc, C("#92400e"));
            FillRect(hat.x - 8f * sc, hat.y, 16f * sc, 2.4f * sc, C("#facc15"));
            Polyline(new List<Vector2> {
                new Vector2(hat.x - 8f * sc, hat.y),
                new Vector2(hat.x + 8f * sc, hat.y),
                new Vector2(hat.x + 8f * sc, hat.y + 2.4f * sc),
                new Vector2(hat.x - 8f * sc, hat.y + 2.4f * sc)
            }, 1.2f * sc, C("#92400e"), true);

            // Sallanan kürek / iş aleti
            float swing = -.5f + Mathf.Sin((float)gameTime * 10f) * .6f;
            Vector2 tool = center + new Vector2(15f * sc, -4f * sc);
            Vector2 handle = tool + RotateLocal(new Vector2(0, -5f * sc), swing);
            Vector2 blade = tool + RotateLocal(new Vector2(0, -13f * sc), swing);
            RotQuad(handle, swing, 2f * sc, 12f * sc, C("#8b5a2b"));
            RotQuad(blade, swing, 9f * sc, 4.5f * sc, C("#374151"));
        }

        void DrawBuild(Edge e, int i, double gm)
        {
            // Prototipteki dBuild(): zoom seviyesinden bağımsız sabit çizgi/etiket ölçüleri.
            const float zw = 1f;
            var P = EPoly(i);
            float f = (float)Math.Max(0, Math.Min(1, (gm - e.bs) / (e.be - e.bs)));
            var pl = new List<Vector2>(P.p);
            Dashed(pl, 4f * zw, 5f * zw, 1.5f * zw, A(C("#ff8a1f"), .55f));
            var part = PathTo(P, f); Color kc = KCol(e);
            Polyline(part, 3f * zw, kc);
            Dashed(part, 1.5f * zw, 5f * zw, 7f * zw, A(kc, .6f));
            var h = PolyAt(i, e.a, f);

            // Prototipteki baret + travers + sallanan kürek animasyonu aynen korunur.
            DrawRailWork(new Vector2(h.x, h.y), h.z, g.gT);
            lbls.Add(new Lbl { s = "%" + (int)Math.Floor(f * 100), x = h.x, y = h.y - 36f, b = 6, alpha = 1 });
        }

        // Etiketleri GUI ile çiz (şehir adları + yer tutucular)
        GUIStyle lblS;
        void EnsureLblStyle() { if (lblS == null) { lblS = new GUIStyle(GUI.skin.label); lblS.alignment = TextAnchor.MiddleCenter; lblS.wordWrap = false; lblS.clipping = TextClipping.Overflow; lblS.padding = new RectOffset(0, 0, 0, 0); } }
        static void SetLabelStyleColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
        }

        void DrawLabel(string s, float x, float y, int b, float alpha = 1)
        {
            if (string.IsNullOrEmpty(s)) return;
            s = Localization.TranslateLegacy(s);
            EnsureLblStyle();
            // İnşa yüzdesi ve tren adları ekran ölçüsünde kalır; şehir adları harita ile büyür.
            float z = (b == 6 || b == 7) ? 1f : MapScale;

            int baseFs = b == 6 ? 10 : b == 7 ? 11 :
                         (b == 4 || b == 1) ? 16 : b == 5 ? 13 : (b == 2 ? 14 : 12);
            int fs = (b == 6 || b == 7) ? baseFs : Mathf.Clamp(Mathf.RoundToInt(baseFs * z), 8, 104);
            lblS.fontSize = fs;
            lblS.fontStyle = b == 3 ? FontStyle.Normal : FontStyle.Bold;

            var sz = lblS.CalcSize(new GUIContent(s));
            float pad = 2.5f * z;
            var r = new Rect(x - sz.x / 2 - pad, y - fs - z, sz.x + 2 * pad, fs + 6 * z);

            // Koyu haritada açık metin + koyu kontur, açık haritada koyu metin + beyaz kontur.
            Color main = b == 6 ? C("#b45309")
                       : b == 7 ? (dark ? C("#f2f7fc") : C("#1d334a"))
                       : b == 3 ? (dark ? C("#d4e0ec") : C("#465b70"))
                       : b == 4 ? (dark ? C("#ffd28b") : C("#965400"))
                       : b == 1 ? (dark ? C("#ffd078") : C("#a64f00"))
                       : b == 2 ? pal.ink
                       : b == 5 ? (dark ? C("#ffd28b") : C("#955000"))
                       : (dark ? C("#f0f5fb") : C("#1d334a"));
            Color halo = b == 6 ? Color.white : (dark ? C("#030a12") : Color.white);

            SetLabelStyleColor(lblS, halo);
            GUI.color = A(Color.white, alpha);
            foreach (var o in new[] { new Vector2(-z, -z), new Vector2(z, -z), new Vector2(-z, z), new Vector2(z, z), new Vector2(0, 1.7f * z), new Vector2(0, -1.7f * z) })
                GUI.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), s, lblS);

            SetLabelStyleColor(lblS, main);
            GUI.color = A(Color.white, alpha);
            GUI.Label(r, s, lblS);
            GUI.color = Color.white;
        }

        struct CachedCityLabel
        {
            public string text;
            public Rect rect;
            public int style;
        }
        readonly List<CachedCityLabel> cachedCityLabels = new List<CachedCityLabel>();
        double cityLabelK = double.NaN, cityLabelOx = double.NaN, cityLabelOy = double.NaN;
        // Son etiket yerleşiminin kamera merkezi; pan eşiği her kareye değil bu noktaya göre ölçülür.
        double cityLabelBuildOx = double.NaN, cityLabelBuildOy = double.NaN;
        Rect cityLabelMapRect;
        int cityLabelStateHash;
        int cityLabelCityCount = -1;
        string cityLabelLanguage;
        string cityLabelCountry;
        Game cityLabelGame;

        int CityLabelStateHash()
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < g.lv.Length; i++) hash = hash * 31 + g.lv[i];
                return hash;
            }
        }

        void RebuildCityLabelLayout()
        {
            cachedCityLabels.Clear();
            var D = g.D;
            float z = MapScale;
            // Etiketleri görünür alanın dışına da yerleştirerek pan sırasında
            // yeni beliren şehirlerin etiketlerini hazır tut.
            Rect labelBounds = new Rect(mapR.x - mapR.width * .5f, mapR.y - mapR.height * .5f,
                mapR.width * 2f, mapR.height * 2f);
            var occupied = new List<Rect>(D.Count * 2);
            for (int i = 0; i < D.Count; i++)
            {
                var city = D[i];
                if (!string.IsNullOrEmpty(city.countryId) && city.countryId != g.CountryId && !IsCountryUnlocked(city.countryId)) continue;
                float radius = (city.h ? 8f : 4.5f) * z;
                float x = sx(city.X), y = sy(city.Y);
                occupied.Add(new Rect(x - radius - 2 * z, y - radius - 2 * z,
                    2 * radius + 4 * z, 2 * radius + 4 * z));
            }

            int[] order = Enumerable.Range(0, D.Count)
                .OrderByDescending(i => D[i].h ? 1 : 0)
                .ThenByDescending(i => g.lv[i] > 0 ? 1 : 0)
                .ThenByDescending(i => g.POP[i]).ToArray();

            for (int oi = 0; oi < order.Length; oi++)
            {
                int i = order[oi];
                var city = D[i];
                if (!string.IsNullOrEmpty(city.countryId) && city.countryId != g.CountryId && !IsCountryUnlocked(city.countryId)) continue;
                float radius = (city.h ? 8f : 4.5f) * z;
                float x = sx(city.X), y = sy(city.Y), height = (city.h ? 15f : 11f) * z;
                int style = g.lv[i] > 0 ? (city.h ? 1 : 0) : (city.h ? 4 : 3);
                lblS.fontSize = Mathf.Clamp(Mathf.RoundToInt((city.h ? 13f : 10f) * z), 7, 104);
                lblS.fontStyle = FontStyle.Bold;
                string displayName = Localization.TranslateLegacy(city.n);
                float textWidth = lblS.CalcSize(new GUIContent(displayName)).x;
                Vector2[] candidates =
                {
                    new Vector2(x, y - radius - 5 * z),
                    new Vector2(x, y + radius + height + 3 * z),
                    new Vector2(x + radius + 4 * z + textWidth / 2, y + height / 3),
                    new Vector2(x - radius - 4 * z - textWidth / 2, y + height / 3),
                    new Vector2(x, y - radius - 5 * z - height),
                    new Vector2(x, y + radius + height * 2 + 4 * z)
                };

                bool placed = false;
                for (int ci = 0; ci < candidates.Length; ci++)
                {
                    Vector2 c = candidates[ci];
                    Rect labelRect = new Rect(c.x - textWidth / 2 - z, c.y - height,
                        textWidth + 2 * z, height + z);
                    if (labelRect.xMin < labelBounds.x || labelRect.xMax > labelBounds.xMax ||
                        labelRect.yMin < labelBounds.y || labelRect.yMax > labelBounds.yMax) continue;
                    bool hit = false;
                    for (int q = 0; q < occupied.Count; q++)
                        if (labelRect.Overlaps(occupied[q])) { hit = true; break; }
                    if (hit) continue;
                    occupied.Add(labelRect);
                    cachedCityLabels.Add(new CachedCityLabel
                    {
                        text = displayName,
                        rect = new Rect(c.x - textWidth / 2, c.y - lblS.fontSize - z,
                            textWidth, lblS.fontSize + 6 * z),
                        style = style
                    });
                    placed = true;
                    break;
                }
                if (!placed && city.h)
                {
                    Vector2 c = candidates[0];
                    cachedCityLabels.Add(new CachedCityLabel
                    {
                        text = displayName,
                        rect = new Rect(c.x - textWidth / 2, c.y - lblS.fontSize - z,
                            textWidth, lblS.fontSize + 6 * z),
                        style = style
                    });
                }
            }

            cityLabelK = k; cityLabelOx = ox; cityLabelOy = oy;
            cityLabelBuildOx = ox; cityLabelBuildOy = oy;
            cityLabelMapRect = mapR;
            cityLabelStateHash = CityLabelStateHash();
            cityLabelCityCount = D.Count;
            cityLabelLanguage = Localization.CurrentLanguage;
            cityLabelCountry = g.CountryId;
            cityLabelGame = g;
        }

        void TranslateCityLabelLayout(float dx, float dy)
        {
            for (int i = 0; i < cachedCityLabels.Count; i++)
            {
                CachedCityLabel label = cachedCityLabels[i];
                label.rect.x += dx;
                label.rect.y += dy;
                cachedCityLabels[i] = label;
            }
        }

        void DrawCachedCityLabel(CachedCityLabel label)
        {
            int b = label.style;
            int baseFs = (b == 4 || b == 1) ? 13 : 10;
            int fs = Mathf.Clamp(Mathf.RoundToInt(baseFs * MapScale), 7, 104);
            lblS.fontSize = fs;
            lblS.fontStyle = b == 3 ? FontStyle.Normal : FontStyle.Bold;
            Color main = b == 3 ? (dark ? C("#d4e0ec") : C("#465b70"))
                       : b == 4 ? (dark ? C("#ffd28b") : C("#965400"))
                       : b == 1 ? (dark ? C("#ffd078") : C("#a64f00"))
                       : (dark ? C("#f0f5fb") : C("#1d334a"));
            Color halo = dark ? C("#030a12") : Color.white;
            Rect r = label.rect;
            GUI.color = Color.white;
            SetLabelStyleColor(lblS, halo);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), label.text, lblS);
            SetLabelStyleColor(lblS, main);
            GUI.Label(r, label.text, lblS);
            GUI.color = Color.white;
        }

        void DrawMapLabels(float t)
        {
            foreach (var l in lbls) DrawLabel(l.s, l.x, l.y, l.b, l.alpha);
            EnsureLblStyle();
            foreach (var pair in worldLabelAnchors)
            {
                float cx = sx(pair.Value.x), cy = sy(pair.Value.y);
                if (mapR.Contains(new Vector2(cx, cy)))
                    DrawLabel(worldLabelNames[pair.Key], cx, cy, 3, .9f);
            }

            int stateHash = CityLabelStateHash();
            bool structuralChange = cityLabelK != k ||
                !cityLabelMapRect.Equals(mapR) || cityLabelStateHash != stateHash ||
                cityLabelCityCount != g.D.Count || cityLabelGame != g ||
                cityLabelCountry != g.CountryId ||
                cityLabelLanguage != Localization.CurrentLanguage;

            if (structuralChange)
            {
                RebuildCityLabelLayout();
            }
            else if (cityLabelOx != ox || cityLabelOy != oy)
            {
                float panX = (float)(ox - cityLabelOx), panY = (float)(oy - cityLabelOy);
                // Eşiği son yerleşim merkezine göre ölç: küçük karelik kaymalar birikerek
                // yarım ekranlık payı doldurduğunda etiketler yeniden yerleştirilir.
                if (Math.Abs(ox - cityLabelBuildOx) > mapR.width * .25f ||
                    Math.Abs(oy - cityLabelBuildOy) > mapR.height * .25f)
                {
                    RebuildCityLabelLayout();
                }
                else
                {
                    TranslateCityLabelLayout(panX, panY);
                    cityLabelOx = ox;
                    cityLabelOy = oy;
                }
            }

            for (int i = 0; i < cachedCityLabels.Count; i++)
                if (mapR.Overlaps(cachedCityLabels[i].rect))
                    DrawCachedCityLabel(cachedCityLabels[i]);

            if (k > k0 * 2.5)
                foreach (var tr in g.trains)
                    DrawLabel(tr.name, (float)tr.sx, (float)tr.sy - 17f, 7);
            foreach (var f in g.fl)
            {
                float a = (float)((g.Now - f.t) / 1.4);
                if (a >= 0 && a <= 1)
                    DrawLabel(f.s, sx(f.X), sy(f.Y) - (14 + a * 30) * MapScale, 2, 1 - a);
            }
        }

        // Dünya haritası etiket ve ülke rozeti verileri oyun örneği başına önbelleğe alınır.
        Game worldCacheGame;
        CountryCatalogFile worldCatalogCache;
        bool worldCatalogLoaded;
        readonly List<string> worldBadgeIds = new List<string>();
        readonly HashSet<string> worldUnlockedCountryIds = new HashSet<string>();
        readonly Dictionary<string, string> worldBadgeNames = new Dictionary<string, string>();
        readonly Dictionary<string, Vector2> worldBadgeAnchors = new Dictionary<string, Vector2>();
        readonly Dictionary<string, Vector2> worldLabelAnchors = new Dictionary<string, Vector2>();
        readonly Dictionary<string, string> worldLabelNames = new Dictionary<string, string>();
        GUISkin worldBadgeSkin;
        GUIStyle worldBadgeButtonStyle, worldBadgeLabelStyle;

        void EnsureWorldMapCache()
        {
            if (worldCacheGame == g) return;
            worldCacheGame = g;
            worldRingCache.Clear();
            activeOutlineCache.Clear();
            worldBadgeIds.Clear(); worldBadgeNames.Clear(); worldBadgeAnchors.Clear(); worldUnlockedCountryIds.Clear();
            worldLabelAnchors.Clear(); worldLabelNames.Clear();
            if (g == null || g.WorldMap == null || g.WorldMap.Count == 0) return;

            var largest = new Dictionary<string, WorldMapRing>();
            foreach (var ring in g.WorldMap)
            {
                if (ring == null || string.IsNullOrEmpty(ring.countryId) || ring.points == null || ring.points.Length < 3) continue;
                WorldMapRing old;
                if (!largest.TryGetValue(ring.countryId, out old) || old.points == null || CountryRingArea(ring.points) > CountryRingArea(old.points))
                    largest[ring.countryId] = ring;
            }

            var unlockedIds = PlayerPrefs.GetString("railine-unlocked-countries-v3", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < unlockedIds.Length; i++) worldUnlockedCountryIds.Add(unlockedIds[i]);

            var catalog = GetCountryCatalogForMap();
            foreach (var pair in largest)
            {
                var ring = pair.Value;
                double sumX = 0, sumY = 0;
                for (int i = 0; i < ring.points.Length; i++) { sumX += ring.points[i].X; sumY += ring.points[i].Y; }
                worldLabelAnchors[pair.Key] = new Vector2((float)(sumX / ring.points.Length), (float)(sumY / ring.points.Length));
                worldLabelNames[pair.Key] = ring.countryName;

                var definition = catalog != null ? CountryCatalog.Find(catalog, pair.Key) : null;
                if (definition == null || !definition.playable || pair.Key == g.CountryId) continue;
                worldBadgeIds.Add(pair.Key);
                worldBadgeNames[pair.Key] = definition.name;
                // Rozet merkezi ilk çizimden önce hazırlanır; ilk tıklama/çizim takılması önlenir.
                worldBadgeAnchors[pair.Key] = CountryBadgeAnchor(ring.points);
            }
        }

        void EnsureWorldBadgeStyles()
        {
            if (worldBadgeSkin == GUI.skin && worldBadgeButtonStyle != null && worldBadgeLabelStyle != null) return;
            worldBadgeSkin = GUI.skin;
            worldBadgeButtonStyle = new GUIStyle(GUI.skin.button);
            worldBadgeButtonStyle.fontStyle = FontStyle.Bold;
            worldBadgeButtonStyle.alignment = TextAnchor.MiddleCenter;
            worldBadgeButtonStyle.padding = new RectOffset(0, 0, 0, 0);
            worldBadgeLabelStyle = new GUIStyle(GUI.skin.label);
            worldBadgeLabelStyle.fontStyle = FontStyle.Bold;
            worldBadgeLabelStyle.alignment = TextAnchor.MiddleCenter;
            worldBadgeLabelStyle.wordWrap = false;
        }

        static double CountryRingArea(P2[] points)
        {
            if (points == null || points.Length < 3) return 0;
            double twiceArea = 0;
            for (int i = 0; i < points.Length; i++)
            {
                P2 a = points[i], b = points[(i + 1) % points.Length];
                twiceArea += a.X * b.Y - b.X * a.Y;
            }
            return Math.Abs(twiceArea) * .5;
        }

        static bool CountryPointInRing(P2[] points, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                var a = points[i]; var b = points[j];
                if ((a.Y > y) != (b.Y > y) &&
                    x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X)
                    inside = !inside;
            }
            return inside;
        }

        static P2 CountryRingInteriorPoint(P2[] points)
        {
            double minX = points.Min(p => p.X), maxX = points.Max(p => p.X);
            double minY = points.Min(p => p.Y), maxY = points.Max(p => p.Y);
            double bestWidth = -1;
            P2 best = new P2((minX + maxX) * .5, (minY + maxY) * .5);
            const int scanLines = 96;
            for (int row = 0; row < scanLines; row++)
            {
                double y = minY + (maxY - minY) * (row + .5) / scanLines;
                var intersections = new List<double>();
                for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                {
                    var a = points[j]; var b = points[i];
                    if ((a.Y > y) == (b.Y > y)) continue;
                    double x = a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                    intersections.Add(x);
                }
                intersections.Sort();
                for (int i = 0; i + 1 < intersections.Count; i += 2)
                {
                    double width = intersections[i + 1] - intersections[i];
                    if (width > bestWidth)
                    {
                        bestWidth = width;
                        best = new P2((intersections[i] + intersections[i + 1]) * .5, y);
                    }
                }
            }
            return best;
        }

        Vector2 CountryBadgeAnchor(P2[] points)
        {
            if (points == null || points.Length < 3) return Vector2.zero;
            double crossSum = 0, cx = 0, cy = 0;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i]; var q = points[(i + 1) % points.Length];
                double cross = p.X * q.Y - q.X * p.Y;
                crossSum += cross; cx += (p.X + q.X) * cross; cy += (p.Y + q.Y) * cross;
            }
            if (Math.Abs(crossSum) > 1e-8)
            {
                var centroid = new P2(cx / (3 * crossSum), cy / (3 * crossSum));
                if (CountryPointInRing(points, centroid.X, centroid.Y))
                    return new Vector2((float)centroid.X, (float)centroid.Y);
            }
            var interior = CountryRingInteriorPoint(points);
            return new Vector2((float)interior.X, (float)interior.Y);
        }
        Vector2 CachedCountryBadgeAnchor(string countryId)
        {
            Vector2 anchor;
            if (worldBadgeAnchors.TryGetValue(countryId, out anchor)) return anchor;

            // Rozet önbellekte yoksa ülkenin kıyı halkasını bulup merkezini hesapla.
            // CountryBadgeAnchor yalnızca P2[] kabul eder; ülke kimliği doğrudan geometri değildir.
            if (g != null && g.WorldMap != null)
            {
                WorldMapRing best = null;
                for (int i = 0; i < g.WorldMap.Count; i++)
                {
                    var ring = g.WorldMap[i];
                    if (ring == null || ring.countryId != countryId || ring.points == null || ring.points.Length < 3) continue;
                    if (best == null || CountryRingArea(ring.points) > CountryRingArea(best.points)) best = ring;
                }
                if (best != null)
                {
                    anchor = CountryBadgeAnchor(best.points);
                    worldBadgeAnchors[countryId] = anchor;
                    return anchor;
                }
            }
            return Vector2.zero;
        }
        Vector2 CountryBadgeScreenPosition(string countryId)
        {
            // Ülke merkezi ekranın dışındaysa işareti harita kenarına yapıştırma.
            // Kenara sıkıştırmak, farklı ülkelerin kilitlerini sol/sağ kenarda üst üste yığar.
            Vector2 world = CachedCountryBadgeAnchor(countryId);
            return new Vector2(sx(world.x), sy(world.y));
        }

        bool IsCountryBadgeVisible(Vector2 position, float scale)
        {
            float half = 19f * scale;
            Rect visibleArea = new Rect(mapR.x + half, mapR.y + half,
                Mathf.Max(0, mapR.width - 2 * half), Mathf.Max(0, mapR.height - 2 * half));
            return visibleArea.Contains(position);
        }

        bool IsCountryBadgePointer(Vector2 point)
        {
            if (g == null || g.WorldMap == null) return false;
            EnsureWorldMapCache();
            float scale = Mathf.Clamp(MapScale, .65f, 1.2f);
            for (int i = 0; i < worldBadgeIds.Count; i++)
            {
                Vector2 pos = CountryBadgeScreenPosition(worldBadgeIds[i]);
                if (!IsCountryBadgeVisible(pos, scale)) continue;
                if (new Rect(pos.x - 17f * scale, pos.y - 17f * scale, 34f * scale, 34f * scale).Contains(point))
                    return true;
            }
            return false;
        }

        CountryCatalogFile GetCountryCatalogForMap()
        {
            if (worldCatalogLoaded) return worldCatalogCache;
            worldCatalogLoaded = true;
            var asset = Resources.Load<TextAsset>("Data/Countries");
            if (asset == null) return null;
            try { worldCatalogCache = CountryCatalog.Load(asset); }
            catch { worldCatalogCache = null; }
            return worldCatalogCache;
        }

        void DrawInternationalRailLabels()
        {
            if (g == null) return;
            for (int i = 0; i < g.E.Count; i++)
            {
                var edge = g.E[i];
                if (!edge.done || string.IsNullOrEmpty(g.D[edge.a].countryId) || string.IsNullOrEmpty(g.D[edge.b].countryId) || g.D[edge.a].countryId == g.D[edge.b].countryId) continue;
                var path = EPoly(i).p;
                if (path == null || path.Length == 0) continue;
                var mid = path[path.Length / 2];
                if (mapR.Contains(mid))
                    DrawLabel(edge.seaCrossing ? "KÖPRÜ / TÜNEL" : "INT", mid.x, mid.y - 7f, 5, .95f);
            }
        }

        void DrawWorldCountryLocks()
        {
            if (g == null || g.WorldMap == null || g.WorldMap.Count == 0) return;
            EnsureWorldMapCache();
            if (worldBadgeIds.Count == 0) return;
            EnsureWorldBadgeStyles();

            float scale = Mathf.Clamp(MapScale, .65f, 1.2f);
            bool showCaption = MapScale > k0 * .85f;
            worldBadgeButtonStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(17f * scale), 10, 18);
            worldBadgeLabelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(10f * scale), 8, 12);

            for (int i = 0; i < worldBadgeIds.Count; i++)
            {
                string countryId = worldBadgeIds[i];
                Vector2 pos = CountryBadgeScreenPosition(countryId);
                if (!IsCountryBadgeVisible(pos, scale)) continue;
                Rect badge = new Rect(pos.x - 17f * scale, pos.y - 17f * scale, 34f * scale, 34f * scale);
                bool unlocked = worldUnlockedCountryIds.Contains(countryId);
                worldBadgeButtonStyle.normal.textColor = unlocked ? C("#8ee0b0") : Color.white;
                worldBadgeButtonStyle.hover.textColor = Color.white;
                if (GUI.Button(badge, unlocked ? new GUIContent("✓") : GUIContent.none, worldBadgeButtonStyle))
                {
                    if (unlocked) OpenCountry(countryId);
                    else UnlockCountryFromMap(countryId);
                }
                if (!unlocked) DrawCountryPadlock(badge);

                if (showCaption)
                {
                    worldBadgeLabelStyle.normal.textColor = unlocked
                        ? C("#9ee6ba") : new Color(.78f, .85f, .92f, .95f);
                    string caption = unlocked ? worldBadgeNames[countryId] : Game.Fmt(CountryUnlockPricing.GetPrice(countryId));
                    GUI.Label(new Rect(pos.x - 76f, pos.y + 18f * scale, 152f, 20f), caption, worldBadgeLabelStyle);
                }
            }
        }
        static Texture2D countryLockIcon;

        // Font/emoji bağımlılığı olmayan, alfa kanallı kilit ikonu.
        Texture2D GetCountryLockIcon()
        {
            if (countryLockIcon != null) return countryLockIcon;
            const int size = 64;
            countryLockIcon = new Texture2D(size, size, TextureFormat.RGBA32, false);
            countryLockIcon.name = "RAILINE_CountryLock";
            countryLockIcon.hideFlags = HideFlags.HideAndDontSave;
            countryLockIcon.filterMode = FilterMode.Bilinear;
            countryLockIcon.wrapMode = TextureWrapMode.Clamp;
            Color clear = new Color(1f, 1f, 1f, 0f);
            Color white = Color.white;
            Color dark = new Color(.07f, .15f, .23f, 1f);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + .5f, py = y + .5f;
                float dx = px - 32f, dy = py - 34f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                bool shackle = py >= 34f && radius >= 12f && radius <= 18f && px >= 12f && px <= 52f;

                float qx = Mathf.Abs(px - 32f) - 19f;
                float qy = Mathf.Abs(py - 21f) - 14f;
                float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                bool body = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) <= 4f;
                Color pixel = (shackle || body) ? white : clear;

                float kx = px - 32f, ky = py - 22f;
                bool keyHead = kx * kx + ky * ky <= 4.5f * 4.5f;
                bool keyStem = Mathf.Abs(kx) <= 2.1f && py >= 11f && py <= 20f;
                if (body && (keyHead || keyStem)) pixel = dark;
                countryLockIcon.SetPixel(x, y, pixel);
            }
            countryLockIcon.Apply(false, true);
            return countryLockIcon;
        }

        void DrawCountryPadlock(Rect badge)
        {
            float side = badge.width * .76f;
            Rect iconRect = new Rect(badge.center.x - side * .5f, badge.center.y - side * .5f, side, side);
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(iconRect, GetCountryLockIcon(), ScaleMode.ScaleToFit, true);
            GUI.color = previous;
        }

        // Harita üstündeki ray türü açılır listesi mapR alanına taşar.
        // Popup üzerindeki fare olayları harita pan/tap kodu tarafından tüketilmemelidir.
        bool IsRailTypePopupPointer(Vector2 point)
        {
            if (!dm || openDropdown != "rail-type") return false;
            const float popupWidth = 190f;
            const float popupHeight = 3f * 38f + 10f;
            float popupX = Mathf.Clamp(tbR.xMax - popupWidth, tbR.x, tbR.xMax - popupWidth);
            Rect popup = new Rect(popupX, tbR.yMax + 4f, popupWidth, popupHeight);
            return popup.Contains(point);
        }

    }
}
