// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Recognises spell signs drawn in the air: circle, triangle, square, zigzag and an upward swipe.
//                  A small template matcher in the style of the "$1 recogniser": the stroke is resampled to evenly
//                  spaced points, centred and scaled, then compared point by point with generated templates.
//                  Closed shapes get a template for every starting corner and both directions, so they can be drawn
//                  any way round; orientation is kept, so a swipe up never reads as a swipe down.
//

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRGestureShapes
    {
        public enum Shape { None = -1, Circle, Triangle, Square, Zigzag, SwipeUp }

        public static readonly string[] Names = { "Circle", "Triangle", "Square", "Zigzag", "Swipe up" };

        const int pointCount = 32;
        const float matchThreshold = 0.28f;         // Mean point distance, as a share of the shape's size

        struct Template
        {
            public Shape Shape;
            public Vector2[] Points;
        }

        static List<Template> templates;

        /// <summary>Best matching shape for a stroke (points in metres on the drawing plane), or None.</summary>
        public static Shape Recognise(List<Vector2> stroke)
        {
            if (stroke.Count < 6)
                return Shape.None;
            EnsureTemplates();
            Vector2[] points = Normalise(Resample(stroke, pointCount));
            if (points == null)
                return Shape.None;

            Shape best = Shape.None;
            float bestDistance = matchThreshold;
            foreach (Template template in templates)
            {
                float distance = MeanDistance(points, template.Points);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = template.Shape;
                }
            }
            return best;
        }

        static void EnsureTemplates()
        {
            if (templates != null)
                return;
            templates = new List<Template>();

            // Reason: a circle is sampled from many starts so wherever the hand begins, one template lines up
            List<Vector2> circle = new List<Vector2>();
            for (int i = 0; i <= 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2f;
                circle.Add(new Vector2(Mathf.Sin(a), Mathf.Cos(a)));
            }
            AddClosed(Shape.Circle, circle, 8);

            Vector2[] triangle = { new Vector2(0, 1), new Vector2(0.87f, -0.5f), new Vector2(-0.87f, -0.5f) };
            AddPolygon(Shape.Triangle, triangle);
            Vector2[] square = { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, -1) };
            AddPolygon(Shape.Square, square);

            Vector2[] zigzag = { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
            Add(Shape.Zigzag, new List<Vector2>(zigzag));
            Add(Shape.Zigzag, new List<Vector2>(Mirror(zigzag)));
            // Lightning-bolt style zigzag drawn top to bottom
            Add(Shape.Zigzag, new List<Vector2> { new Vector2(0.4f, 1), new Vector2(-0.4f, 0.2f), new Vector2(0.4f, -0.2f), new Vector2(-0.4f, -1) });
            Add(Shape.Zigzag, new List<Vector2> { new Vector2(-0.4f, 1), new Vector2(0.4f, 0.2f), new Vector2(-0.4f, -0.2f), new Vector2(0.4f, -1) });

            Add(Shape.SwipeUp, new List<Vector2> { new Vector2(0, -1), new Vector2(0, 1) });
        }

        /// <summary>Polygon traced from each corner, clockwise and anticlockwise, back to where it started.</summary>
        static void AddPolygon(Shape shape, Vector2[] corners)
        {
            for (int direction = 0; direction < 2; direction++)
            {
                for (int start = 0; start < corners.Length; start++)
                {
                    List<Vector2> path = new List<Vector2>();
                    for (int i = 0; i <= corners.Length; i++)
                    {
                        int step = direction == 0 ? i : -i;
                        path.Add(corners[((start + step) % corners.Length + corners.Length) % corners.Length]);
                    }
                    Add(shape, path);
                }
            }
        }

        static void AddClosed(Shape shape, List<Vector2> loop, int starts)
        {
            int n = loop.Count - 1;
            for (int direction = 0; direction < 2; direction++)
            {
                for (int s = 0; s < starts; s++)
                {
                    int start = s * n / starts;
                    List<Vector2> path = new List<Vector2>();
                    for (int i = 0; i <= n; i++)
                    {
                        int step = direction == 0 ? i : -i;
                        path.Add(loop[((start + step) % n + n) % n]);
                    }
                    Add(shape, path);
                }
            }
        }

        static IEnumerable<Vector2> Mirror(Vector2[] points)
        {
            foreach (Vector2 p in points)
                yield return new Vector2(-p.x, p.y);
        }

        static void Add(Shape shape, List<Vector2> path)
        {
            templates.Add(new Template { Shape = shape, Points = Normalise(Resample(path, pointCount)) });
        }

        static List<Vector2> Resample(List<Vector2> path, int count)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++)
                length += Vector2.Distance(path[i - 1], path[i]);
            List<Vector2> result = new List<Vector2>(count) { path[0] };
            if (length < 1e-5f)
                return result;

            float interval = length / (count - 1);
            float carried = 0f;
            Vector2 previous = path[0];
            for (int i = 1; i < path.Count && result.Count < count; i++)
            {
                Vector2 current = path[i];
                float segment = Vector2.Distance(previous, current);
                while (carried + segment >= interval && result.Count < count)
                {
                    float t = (interval - carried) / segment;
                    previous = Vector2.Lerp(previous, current, t);
                    result.Add(previous);
                    segment = Vector2.Distance(previous, current);
                    carried = 0f;
                }
                carried += segment;
                previous = current;
            }
            while (result.Count < count)
                result.Add(path[path.Count - 1]);
            return result;
        }

        /// <summary>Centres on the centroid and scales uniformly so the larger side is 1 (lines stay lines).</summary>
        static Vector2[] Normalise(List<Vector2> points)
        {
            if (points.Count < pointCount)
                return null;
            Vector2 min = points[0], max = points[0], centroid = Vector2.zero;
            foreach (Vector2 p in points)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
                centroid += p;
            }
            centroid /= points.Count;
            float size = Mathf.Max(max.x - min.x, max.y - min.y);
            if (size < 1e-5f)
                return null;

            Vector2[] result = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++)
                result[i] = (points[i] - centroid) / size;
            return result;
        }

        static float MeanDistance(Vector2[] a, Vector2[] b)
        {
            float total = 0f;
            for (int i = 0; i < a.Length; i++)
                total += Vector2.Distance(a[i], b[i]);
            return total / a.Length;
        }
    }
}
