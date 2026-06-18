using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

namespace 测绘插件
{
    public class 基础命令
    {
        private const string LabelLayer = "DMZJ";

        [CommandMethod("LabelCoord")]
        public void LabelCoord()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var ppo = new PromptPointOptions("请指定标注点: ");
                var ppr = ed.GetPoint(ppo);
                if (ppr.Status != PromptStatus.OK) return;
                Point3d pt = ppr.Value;

                var pso = new PromptPointOptions("请指定注记位置: ");
                pso.UseBasePoint = true;
                pso.BasePoint = pt;
                var psr = ed.GetPoint(pso);
                if (psr.Status != PromptStatus.OK) return;
                Point3d labelPt = psr.Value;

                // 计算文字高度
                double dist = SurveyUtils.Distance(pt, labelPt);
                double TextH = Math.Max(1.0, Math.Ceiling(dist * 0.05));

                string fmt = "F3";
                string text = $"X={pt.Y.ToString(fmt)}\nY={pt.X.ToString(fmt)}\nZ={pt.Z.ToString(fmt)}";

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    // 打开块表
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    // 创建多重引线
                    MLeader mLeader = new MLeader();
                    mLeader.SetDatabaseDefaults();

                    // 设置文字高度
                    mLeader.TextHeight = TextH;

                    // 设置文字内容
                    mLeader.ContentType = ContentType.MTextContent;
                    MText mText = new MText();
                    mText.Contents = text;
                    mText.TextHeight = TextH;
                    mText.Location = labelPt;
                    mLeader.MText = mText;

                    // 添加引线
                    int leaderIndex = mLeader.AddLeader();
                    mLeader.AddLeaderLine(leaderIndex);

                    // 设置引线顶点（标注点）
                    mLeader.AddFirstVertex(leaderIndex, pt);

                    // 设置引线终点（注记位置）
                    mLeader.AddLastVertex(leaderIndex, labelPt);

                    // 设置箭头大小（可选，与文字高度成比例）
                    mLeader.ArrowSize = TextH * 0.8;

                    // 添加到模型空间
                    btr.AppendEntity(mLeader);
                    tr.AddNewlyCreatedDBObject(mLeader, true);

                    tr.Commit();
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }

        [CommandMethod("Azimuth")]
        public void CalcAzimuth()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            try
            {
                var ppo = new PromptPointOptions("请指定起点: ");
                var ppr1 = ed.GetPoint(ppo);
                if (ppr1.Status != PromptStatus.OK) return;

                ppo.Message = "请指定终点: ";
                ppo.UseBasePoint = true;
                ppo.BasePoint = ppr1.Value;
                var ppr2 = ed.GetPoint(ppo);
                if (ppr2.Status != PromptStatus.OK) return;

                Point3d p1 = ppr1.Value;
                Point3d p2 = ppr2.Value;

                double dx = p2.X - p1.X;
                double dy = p2.Y - p1.Y;
                double dz = p2.Z - p1.Z;

                double horizDist = Math.Sqrt(dx * dx + dy * dy);
                double slopeDist = Math.Sqrt(dx * dx + dy * dy + dz * dz);

                // 方位角：从北方向(Y轴)顺时针计算
                double azimuthDeg = Math.Atan2(dx, dy) * 180.0 / Math.PI;
                if (azimuthDeg < 0) azimuthDeg += 360.0;

                double d = azimuthDeg;
                int deg = (int)d;
                double minPart = (d - deg) * 60.0;
                int min = (int)minPart;
                double sec = (minPart - min) * 60.0;

                ed.WriteMessage($"\n方位角: {deg}°{min:00}′{sec:00.0}″");
                ed.WriteMessage($"\n平距: {horizDist:F3}m");
                ed.WriteMessage($"\n斜距: {slopeDist:F3}m");
                ed.WriteMessage($"\n高差: {dz:F3}m (终点-起点)\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }

        [CommandMethod("AreaCalc")]
        public void LabelArea()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var peo = new PromptEntityOptions("请选择闭合多段线: ");
                peo.SetRejectMessage("必须选择闭合多段线。\n");
                peo.AddAllowedClass(typeof(Polyline), true);
                var per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK) return;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var pl = tr.GetObject(per.ObjectId, OpenMode.ForRead) as Polyline;
                    if (pl == null || !pl.Closed)
                    {
                        ed.WriteMessage("所选多段线未闭合。\n");
                        return;
                    }

                    double areaM2 = Math.Abs(pl.Area);
                   // double areaMu = areaM2 / (2000.0 / 3.0);

                    // 形心
                    double cx = 0, cy = 0, cz = 0;
                    int n = pl.NumberOfVertices;
                    for (int i = 0; i < n; i++)
                    {
                        var pt = pl.GetPoint3dAt(i);
                        cx += pt.X; cy += pt.Y; cz += pt.Z;
                    }
                    var centroid = new Point3d(cx / n, cy / n, cz / n);

                    string text = $"面积={areaM2:F2}㎡";

                    SurveyUtils.EnsureLayer(db, tr, LabelLayer, 2);
                    var mtext = new MText
                    {
                        Location = centroid,
                        Contents = text,
                        TextHeight = 2.5,
                        Layer = LabelLayer,
                        Attachment = AttachmentPoint.MiddleCenter
                    };
                    SurveyUtils.AddEntityToModelSpace(db, tr, mtext);

                    tr.Commit();
                }

                ed.WriteMessage($"面积计算完成\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }

        [CommandMethod("Slope")]
        public void CalcSlope()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            try
            {
                var ppo = new PromptPointOptions("请指定第一点: ");
                var ppr1 = ed.GetPoint(ppo);
                if (ppr1.Status != PromptStatus.OK) return;

                ppo.Message = "请指定第二点: ";
                ppo.UseBasePoint = true;
                ppo.BasePoint = ppr1.Value;
                var ppr2 = ed.GetPoint(ppo);
                if (ppr2.Status != PromptStatus.OK) return;

                Point3d p1 = ppr1.Value;
                Point3d p2 = ppr2.Value;

                double dx = p2.X - p1.X;
                double dy = p2.Y - p1.Y;
                double dz = p2.Z - p1.Z;

                double horizDist = Math.Sqrt(dx * dx + dy * dy);

                if (horizDist < 1e-9)
                {
                    ed.WriteMessage("两点水平距离为零，无法计算坡度。\n");
                    return;
                }

                double slopePct = Math.Abs(dz) / horizDist * 100.0;
                double ratio = horizDist / Math.Abs(dz);

                ed.WriteMessage($"\n高差: {dz:F3}m");
                ed.WriteMessage($"\n水平距离: {horizDist:F3}m");
                ed.WriteMessage($"\n坡度: {slopePct:F2}%  (1:{ratio:F1})\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }
    }
}
