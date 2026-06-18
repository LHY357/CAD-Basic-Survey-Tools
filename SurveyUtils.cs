using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace 测绘插件
{
   
    
    
    public static class SurveyUtils
    {
        public static List<Point3d> ExtractVertices(Curve curve, Transaction tr)
        {
            var pts = new List<Point3d>();

            if (curve is Polyline pl)
            {
                int vcnt = pl.NumberOfVertices;
                for (int i = 0; i < vcnt; i++)
                    pts.Add(pl.GetPoint3dAt(i));
            }
            else if (curve is Polyline3d pl3d)
            {
                foreach (ObjectId vId in pl3d)
                {
                    var v = tr.GetObject(vId, OpenMode.ForRead) as PolylineVertex3d;
                    if (v != null)
                        pts.Add(v.Position);
                }
            }
            else
            {
                try
                {
                    pts.Add(curve.StartPoint);
                    pts.Add(curve.EndPoint);
                }
                catch { }
            }

            return pts;
        }

        public static List<double> SegmentLengths(List<Point3d> pts)
        {
            var segs = new List<double>();
            for (int i = 0; i < pts.Count - 1; i++)
                segs.Add(pts[i].DistanceTo(pts[i + 1]));
            return segs;
        }

        public static double TotalLength(List<double> segLens)
        {
            return segLens.Sum();
        }

        public static Point3d InterpolateAlong(List<Point3d> pts, List<double> segLens, double targetDist)
        {
            if (targetDist <= 0) return pts[0];
            double cum = 0.0;
            for (int i = 0; i < segLens.Count; i++)
            {
                double seg = segLens[i];
                if (cum + seg >= targetDist)
                {
                    double remain = targetDist - cum;
                    double t = seg > 0 ? remain / seg : 0.0;
                    Point3d a = pts[i];
                    Point3d b = pts[i + 1];
                    return new Point3d(
                        a.X + (b.X - a.X) * t,
                        a.Y + (b.Y - a.Y) * t,
                        a.Z + (b.Z - a.Z) * t);
                }
                cum += seg;
            }
            return pts.Last();
        }

        public static ObjectIdCollection AddEntityToModelSpace(Database db, Transaction tr, Entity ent)
        {
            var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
            var btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite) as BlockTableRecord;
            var ids = new ObjectIdCollection();
            btr.AppendEntity(ent);
            tr.AddNewlyCreatedDBObject(ent, true);
            ids.Add(ent.ObjectId);
            return ids;
        }

        public static void EnsureLayer(Database db, Transaction tr, string layerName, short colorIndex = 1)
        {
            var lt = tr.GetObject(db.LayerTableId, OpenMode.ForRead) as LayerTable;
            if (lt.Has(layerName)) return;

            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = layerName,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex)
            };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }


        public static double Distance(Point2d a1, Point2d a2)
        {
            
            return a1.GetDistanceTo(a2);
        }
        public static double Distance(Point3d a1, Point3d a2)
        {
            double dx = a1.X - a2.X;
            double dy = a1.Y - a2.Y;
            return Math.Sqrt(dx * dx + dy * dy);


        }


        public static double DistanceSquared(Point2d a, Point2d b)
        {
            double dx = a.X - b.X;
            double dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }


        /// <summary>
        /// 计算以O为顶点，OA与OB之间的夹角（度数）
        /// </summary>
        public static double GetAngle(Point2d O, Point2d A, Point2d B)
        {
            Vector2d vecOA = A - O;
            Vector2d vecOB = B - O;

   
            if (vecOA.Length == 0 || vecOB.Length == 0)
                return 0.0;

            // GetAngleBetween 直接返回 弧度
            double rad = vecOA.GetAngleTo(vecOB);
            return rad * 180.0 / Math.PI;
        }
        public static double GetAngle(Point3d O, Point3d A, Point3d B)
        {
            Vector3d vecOA = A - O;
            Vector3d vecOB = B - O;

            // 转为XY平面二维向量
            Vector2d v2A = new Vector2d(vecOA.X, vecOA.Y);
            Vector2d v2B = new Vector2d(vecOB.X, vecOB.Y);

            if (v2A.Length == 0 || v2B.Length == 0)
                return 0.0;

            // GetAngleBetween 直接返回 弧度
            double rad = v2A.GetAngleTo(v2B);
            return rad * 180.0 / Math.PI;


        }


            #region 点判断
            /// <summary>
            /// 判断点是否在多边形内
            /// </summary>
            public static bool IsPointInPolyline(Polyline pl, Point3d pt)
            {
                int n = pl.NumberOfVertices;
                if (n < 3) return false;

                bool inside = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    double xi = pl.GetPoint2dAt(i).X, yi = pl.GetPoint2dAt(i).Y;
                    double xj = pl.GetPoint2dAt(j).X, yj = pl.GetPoint2dAt(j).Y;

                    if (((yi > pt.Y) != (yj > pt.Y)) &&
                        (pt.X < (xj - xi) * (pt.Y - yi) / (yj - yi) + xi))
                        inside = !inside;
                }
                return inside;
            }



            /// <summary>
            /// 计算三点角度（顶点为current）


            #region 曲线处理
            /// <summary>
            /// 创建XY平面投影曲线（Z=0）
            /// </summary>
            public static Curve MakeFlatCurve(Curve c, Transaction tr)
            {
                if (c is Polyline pl)
                {
                    var flat = new Polyline();
                    for (int i = 0; i < pl.NumberOfVertices; i++)
                    {
                        var pt = pl.GetPoint2dAt(i);
                        flat.AddVertexAt(i, pt, pl.GetBulgeAt(i), pl.GetStartWidthAt(i), pl.GetEndWidthAt(i));
                    }
                    if (pl.Closed) flat.Closed = true;
                    return flat;
                }
                else if (c is Polyline3d pl3d)
                {
                    var pts = new Point3dCollection();
                    foreach (ObjectId vId in pl3d)
                    {
                        var v = tr.GetObject(vId, OpenMode.ForRead) as PolylineVertex3d;
                        if (v != null)
                            pts.Add(new Point3d(v.Position.X, v.Position.Y, 0));
                    }
                    if (pts.Count >= 2)
                        return new Polyline3d(Poly3dType.SimplePoly, pts, pl3d.Closed);
                    return null;
                }
                else if (c is Line ln)
                {
                    return new Line(
                        new Point3d(ln.StartPoint.X, ln.StartPoint.Y, 0),
                        new Point3d(ln.EndPoint.X, ln.EndPoint.Y, 0));
                }
                return null;
            }
            #endregion




            /// <summary>
            /// 添加直线
            /// </summary>
            public static void AddLine(Database db, Transaction tr, double x1, double y1, double x2, double y2,
                                      string layer, short color)
            {
                var line = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
                line.Layer = layer;
                line.ColorIndex = color;
                AddEntityToModelSpace(db, tr, line);
            }

            /// <summary>
            /// 获取合适的步长
            /// </summary>
            public static double GetNiceStep(double range, int targetTicks)
            {
                if (range <= 0) return 1;

                double raw = range / targetTicks;
                double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
                double residual = raw / magnitude;

                double nice;
                if (residual <= 1.5) nice = 1;
                else if (residual <= 3) nice = 2;
                else if (residual <= 7) nice = 5;
                else nice = 10;

                return nice * magnitude;
            }
            #endregion

            #region 点排序算法
            /// <summary>
            /// 贪心算法连接点（最近邻策略）
            /// </summary>
            public static List<Point2d> GreedyConnectPoints(List<Point2d> sourcePoints)
            {
                if (sourcePoints.Count <= 1)
                    return new List<Point2d>(sourcePoints);

                var allPts = new List<Point2d>(sourcePoints);
                var result = new List<Point2d>();
                var visited = new bool[allPts.Count];

                // 从最左下点开始
                Point2d current = GetLeftBottomPoint(allPts);
                int curIndex = FindPointIndex(allPts, current);
                visited[curIndex] = true;
                result.Add(current);

                while (result.Count < allPts.Count)
                {
                    bool hasPrevious = result.Count >= 2;
                    Point2d previous = hasPrevious ? result[result.Count - 2] : Point2d.Origin;

                    int nextIndex = SelectBestNextPoint(current, hasPrevious, previous, allPts, visited);
                    if (nextIndex == -1) break;

                    // 检查急转弯
                    if (hasPrevious && result.Count >= 2)
                    {
                        double angle = GetAngle(current, previous, allPts[nextIndex]);
                        if (angle < 45)
                        {
                            int alternativeIndex = FindAlternativePoint(current, previous, allPts, visited, nextIndex);
                            if (alternativeIndex != -1)
                                nextIndex = alternativeIndex;
                        }
                    }

                    current = allPts[nextIndex];
                    visited[nextIndex] = true;
                    result.Add(current);
                }

                return result;
            }

            private static int SelectBestNextPoint(Point2d current, bool hasPrevious, Point2d previous,
                List<Point2d> allPts, bool[] visited)
            {
                var candidates = new List<(int index, double distance)>();
                for (int i = 0; i < allPts.Count; i++)
                {
                    if (visited[i]) continue;
                    double dist = Distance(current, allPts[i]);
                    candidates.Add((i, dist));
                }

                if (candidates.Count == 0) return -1;
                if (candidates.Count == 1) return candidates[0].index;

                candidates.Sort((a, b) => a.distance.CompareTo(b.distance));

                double minDist = candidates[0].distance;
                double dynamicTolerance = Math.Max(minDist * 0.2, 0.1);

                var closePoints = new List<int>();
                foreach (var c in candidates)
                {
                    if (c.distance <= minDist + dynamicTolerance)
                        closePoints.Add(c.index);
                    else
                        break;
                }

                if (closePoints.Count == 1)
                    return closePoints[0];

                if (hasPrevious)
                {
                    double maxAngle = -1;
                    int bestIndex = closePoints[0];

                    foreach (int idx in closePoints)
                    {
                        double angle = GetAngle(current, previous, allPts[idx]);
                        if (angle > maxAngle)
                        {
                            maxAngle = angle;
                            bestIndex = idx;
                        }
                    }
                    return bestIndex;
                }

                return closePoints[0];
            }

            private static int FindAlternativePoint(Point2d current, Point2d previous,
                List<Point2d> allPts, bool[] visited, int excludedIndex)
            {
                int bestIndex = -1;
                double bestScore = double.MaxValue;

                for (int i = 0; i < allPts.Count; i++)
                {
                    if (visited[i] || i == excludedIndex) continue;

                    double angle = GetAngle(current, previous, allPts[i]);
                    if (angle >= 45)
                    {
                        double dist = Distance(current, allPts[i]);
                        double score = dist * 0.7 + angle * 0.3;

                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestIndex = i;
                        }
                    }
                }

                return bestIndex;
            }

            private static int FindPointIndex(List<Point2d> pts, Point2d target)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    if (Math.Abs(pts[i].X - target.X) < 1e-9 &&
                        Math.Abs(pts[i].Y - target.Y) < 1e-9)
                    {
                        return i;
                    }
                }
                return 0;
            }

            private static Point2d GetLeftBottomPoint(List<Point2d> pts)
            {
                Point2d start = pts[0];
                foreach (var p in pts)
                {
                    if (p.X < start.X || (Math.Abs(p.X - start.X) < 1e-9 && p.Y < start.Y))
                        start = p;
                }
                return start;
            }

            /// <summary>
            /// 计算凸包（Graham Scan算法）
            /// </summary>
            public static List<Point2d> ComputeConvexHull(List<Point2d> points)
            {
                if (points == null || points.Count < 3)
                    return new List<Point2d>(points);

                Point2d startPoint = GetLeftBottomPoint(points);
                List<Point2d> sortedPoints = new List<Point2d>(points);
                sortedPoints.Remove(startPoint);

                sortedPoints.Sort((a, b) =>
                {
                    double angleA = Math.Atan2(a.Y - startPoint.Y, a.X - startPoint.X);
                    double angleB = Math.Atan2(b.Y - startPoint.Y, b.X - startPoint.X);

                    if (Math.Abs(angleA - angleB) < 1e-9)
                    {
                        double distA = DistanceSquared(startPoint, a);
                        double distB = DistanceSquared(startPoint, b);
                        return distA.CompareTo(distB);
                    }

                    return angleA.CompareTo(angleB);
                });

                List<Point2d> filteredPoints = new List<Point2d>();
                for (int i = 0; i < sortedPoints.Count; i++)
                {
                    while (i < sortedPoints.Count - 1 &&
                           IsCollinear(startPoint, sortedPoints[i], sortedPoints[i + 1]))
                    {
                        i++;
                    }
                    filteredPoints.Add(sortedPoints[i]);
                }

                List<Point2d> hull = new List<Point2d>();
                hull.Add(startPoint);
                if (filteredPoints.Count > 0)
                    hull.Add(filteredPoints[0]);
                if (filteredPoints.Count > 1)
                    hull.Add(filteredPoints[1]);

                for (int i = 2; i < filteredPoints.Count; i++)
                {
                    while (hull.Count >= 2 &&
                           CrossProduct(hull[hull.Count - 2], hull[hull.Count - 1], filteredPoints[i]) <= 0)
                    {
                        hull.RemoveAt(hull.Count - 1);
                    }
                    hull.Add(filteredPoints[i]);
                }

                return hull;
            }

            private static bool IsCollinear(Point2d p1, Point2d p2, Point2d p3)
            {
                double cross = CrossProduct(p1, p2, p3);
                return Math.Abs(cross) < 1e-9;
            }

            private static double CrossProduct(Point2d p1, Point2d p2, Point2d p3)
            {
                double x1 = p2.X - p1.X;
                double y1 = p2.Y - p1.Y;
                double x2 = p3.X - p1.X;
                double y2 = p3.Y - p1.Y;
                return x1 * y2 - y1 * x2;
            }
            #endregion

            #region 创建多段线
            /// <summary>
            /// 从点列表创建多段线
            /// </summary>
            public static Polyline CreatePolyline(List<Point2d> points, bool isClosed = false)
            {
                var pl = new Polyline();
                for (int i = 0; i < points.Count; i++)
                {
                    pl.AddVertexAt(i, points[i], 0, 0, 0);
                }
                pl.Closed = isClosed;
                return pl;
            }
            #endregion
        }
    }































