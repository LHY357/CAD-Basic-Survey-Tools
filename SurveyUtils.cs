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



    }
}
