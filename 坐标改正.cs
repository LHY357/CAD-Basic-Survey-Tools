using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;

namespace 测绘插件
{
    public class 坐标改正
    {
        [CommandMethod("CoordAdj")]
        public void CoordCorrect()
        {
            Document doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // ====== 第一步：从CAD选取源点和目标点对 ======
                var srcPts = new List<Point3d>();
                var dstPts = new List<Point3d>();

                ed.WriteMessage("\n===== 选取控制点对（至少2对）=====");
                ed.WriteMessage("\n请先选取源坐标系的点，再选取对应目标坐标系的点。\n");

                while (true)
                {
                    var ppoSrc = new PromptPointOptions($"\n选取第{srcPts.Count + 1}个源点（回车结束选取）: ");
                    ppoSrc.AllowNone = true;
                    var pprSrc = ed.GetPoint(ppoSrc);
                    if (pprSrc.Status == PromptStatus.Cancel)
                    {
                        return;  // 按 ESC 直接退出
                    }
                    if (pprSrc.Status == PromptStatus.None)
                    {
                        if (srcPts.Count >= 2) break;
                        ed.WriteMessage("至少需要2对控制点。\n");
                        continue;
                    }
                    
                    if (pprSrc.Status != PromptStatus.OK) return;

                    var ppoDst = new PromptPointOptions($"选取第{srcPts.Count + 1}个目标点: ");
                    var pprDst = ed.GetPoint(ppoDst);
                    if (pprDst.Status != PromptStatus.OK) return;

                    srcPts.Add(pprSrc.Value);
                    dstPts.Add(pprDst.Value);
                    ed.WriteMessage($"  已记录第{srcPts.Count}对控制点\n");

                    if (srcPts.Count >= 2)
                    {
                        ed.WriteMessage("（回车可结束选取，或继续选取更多点对）\n");
                    }
                }

                ed.WriteMessage($"\n共选取 {srcPts.Count} 对控制点\n");

                // ====== 第二步：计算四参数 ======
                double a, b, dx, dy;
                if (!ComputeFourParam(srcPts, dstPts, out a, out b, out dx, out dy))
                {
                    ed.WriteMessage("四参数计算失败。\n");
                    return;
                }

                double k = Math.Sqrt(a * a + b * b);
                double angle = Math.Atan2(b, a) * 180.0 / Math.PI;

                ed.WriteMessage($"\n===== 四参数计算结果 =====");
                ed.WriteMessage($"\n尺度K = {k:F6}");
                ed.WriteMessage($"\n旋转角 = {angle:F4}°");
                ed.WriteMessage($"\na = {a:F8}, b = {b:F8}");
                ed.WriteMessage($"\ndx = {dx:F4}, dy = {dy:F4}\n");

                // ====== 第三步：框选要转换的对象 ======
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请框选要转换的对象: "
                };
                var psr = ed.GetSelection(pso);
                if (psr.Status != PromptStatus.OK)
                {
                    ed.WriteMessage("未选择对象，仅计算了参数。\n");
                    return;
                }

                int transformed = 0;
                int skipped = 0;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in psr.Value.GetObjectIds())
                    {
                        var ent = tr.GetObject(id, OpenMode.ForWrite) as Entity;
                        if (ent == null) continue;

                        Point3d oldPos = Point3d.Origin;
                        bool handled = false;

                        if (ent is Circle c) { oldPos = c.Center; handled = true; }
                        else if (ent is BlockReference br) { oldPos = br.Position; handled = true; }
                        else if (ent is DBPoint dp) { oldPos = dp.Position; handled = true; }
                        else if (ent is DBText txt) { oldPos = txt.Position; handled = true; }
                        else if (ent is MText mtxt) { oldPos = mtxt.Location; handled = true; }
                        else if (ent is Polyline pl)
                        {
                            for (int v = 0; v < pl.NumberOfVertices; v++)
                            {
                                var vOld = pl.GetPoint3dAt(v);
                                double vx = a * vOld.X - b * vOld.Y + dx;
                                double vy = b * vOld.X + a * vOld.Y + dy;
                                pl.SetPointAt(v, new Point2d(vx, vy));
                            }
                            handled = true;
                            transformed++;
                            continue;
                        }
                        else if (ent is Line ln)
                        {
                            var sOld = ln.StartPoint;
                            var eOld = ln.EndPoint;
                            double sx = a * sOld.X - b * sOld.Y + dx;
                            double sy = b * sOld.X + a * sOld.Y + dy;
                            double ex = a * eOld.X - b * eOld.Y + dx;
                            double ey = b * eOld.X + a * eOld.Y + dy;
                            ln.StartPoint = new Point3d(sx, sy, sOld.Z);
                            ln.EndPoint = new Point3d(ex, ey, eOld.Z);
                            handled = true;
                            transformed++;
                            continue;
                        }

                        if (!handled) { skipped++; continue; }

                        double x2 = a * oldPos.X - b * oldPos.Y + dx;
                        double y2 = b * oldPos.X + a * oldPos.Y + dy;
                        var newPos = new Point3d(x2, y2, oldPos.Z);

                        if (ent is Circle circle) circle.Center = newPos;
                        else if (ent is BlockReference blockRef) blockRef.Position = newPos;
                        else if (ent is DBPoint dbPt) dbPt.Position = newPos;
                        else if (ent is DBText txt2) txt2.Position = newPos;
                        else if (ent is MText mtxt2) mtxt2.Location = newPos;

                        transformed++;
                    }

                    tr.Commit();
                }

                ed.WriteMessage($"\n坐标改正完成: 转换 {transformed} 个对象");
                if (skipped > 0) ed.WriteMessage($"，跳过 {skipped} 个不支持的类型");
                ed.WriteMessage("\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }

        private bool ComputeFourParam(List<Point3d> src, List<Point3d> dst,
            out double a, out double b, out double dx, out double dy)
        {
            a = 1; b = 0; dx = 0; dy = 0;
            int n = src.Count;
            if (n < 2) return false;

            double[,] AtA = new double[4, 4];
            double[] AtL = new double[4];

            for (int i = 0; i < n; i++)
            {
                double x1 = src[i].X;
                double y1 = src[i].Y;
                double x2 = dst[i].X;
                double y2 = dst[i].Y;

                double[] r1 = { x1, -y1, 1, 0 };
                double[] r2 = { y1, x1, 0, 1 };

                for (int j = 0; j < 4; j++)
                {
                    for (int k = 0; k < 4; k++)
                        AtA[j, k] += r1[j] * r1[k] + r2[j] * r2[k];
                    AtL[j] += r1[j] * x2 + r2[j] * y2;
                }
            }

            try
            {
                var sol = SolveLinearSystem(AtA, AtL);
                a = sol[0]; b = sol[1]; dx = sol[2]; dy = sol[3];
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static double[] SolveLinearSystem(double[,] A, double[] b)
        {
            int n = b.Length;
            double[,] M = new double[n, n + 1];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++) M[i, j] = A[i, j];
                M[i, n] = b[i];
            }

            for (int k = 0; k < n; k++)
            {
                int maxRow = k;
                double maxVal = Math.Abs(M[k, k]);
                for (int i = k + 1; i < n; i++)
                {
                    if (Math.Abs(M[i, k]) > maxVal)
                    { maxVal = Math.Abs(M[i, k]); maxRow = i; }
                }
                if (maxVal < 1e-15) throw new System.Exception("矩阵奇异");

                if (maxRow != k)
                {
                    for (int j = k; j <= n; j++)
                    { double t = M[k, j]; M[k, j] = M[maxRow, j]; M[maxRow, j] = t; }
                }

                double pivot = M[k, k];
                for (int j = k; j <= n; j++) M[k, j] /= pivot;
                for (int i = 0; i < n; i++)
                {
                    if (i == k) continue;
                    double f = M[i, k];
                    for (int j = k; j <= n; j++) M[i, j] -= f * M[k, j];
                }
            }

            double[] x = new double[n];
            for (int i = 0; i < n; i++) x[i] = M[i, n];
            return x;
        }
    }
}
