using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Media3D;

namespace 测绘插件
{
    public class 绘制断面图
    {
        private const string SectionLayer = "DMZJ";
        private const string CutLineLayer = "DMJX";
        private const double ToleranceCoefficient = 0.2;

        [CommandMethod("DMT")]
        public void DrawSection()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 1. 选择中心线
                var peo = new PromptEntityOptions("\n请选择中心线(多段线/三维多段线): ");
                peo.SetRejectMessage("必须选择多段线或三维多段线。\n");
                peo.AddAllowedClass(typeof(Polyline), true);
                peo.AddAllowedClass(typeof(Polyline3d), true);
                var per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK) return;

                // 2. 切割间距
                var pdoInterval = new PromptDoubleOptions("\n截面间距(米) <10>: ") { DefaultValue = 10.0 };
                var pdrInterval = ed.GetDouble(pdoInterval);
                if (pdrInterval.Status != PromptStatus.OK) return;
                double interval = pdrInterval.Value;

                // 3. 截线长度
                var pdoLen = new PromptDoubleOptions("截线长度(米) <50>: ") { DefaultValue = 50.0 };
                var pdrLen = ed.GetDouble(pdoLen);
                if (pdrLen.Status != PromptStatus.OK) return;
                double cutLength = pdrLen.Value;

                // 4. 选择闭合范围线
                var peoBoundary = new PromptEntityOptions("\n请选择闭合范围线(多段线): ");
                peoBoundary.SetRejectMessage("必须选择闭合多段线。\n");
                peoBoundary.AddAllowedClass(typeof(Polyline), true);
                var perBoundary = ed.GetEntity(peoBoundary);
                if (perBoundary.Status != PromptStatus.OK) return;

                // 5. 插入点
                var ppo = new PromptPointOptions("\n请指定断面图左下角插入点: ");
                var ppr = ed.GetPoint(ppo);
                if (ppr.Status != PromptStatus.OK) return;
                Point3d insertPt = ppr.Value;

                double halfLen = cutLength / 2.0;

                // ====== 第一阶段：读中心线、收集地形ObjectId、绘制截线 ======
                List<Point3d> centerPts;
                List<double> segLens;
                double totalLen;
                var terrainIds = new List<ObjectId>();
                var stations = new List<(int index, double chainage, Point3d pt, Vector3d perp)>();

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    // 读中心线
                    var curve = tr.GetObject(per.ObjectId, OpenMode.ForRead) as Curve;
                    if (curve == null) { ed.WriteMessage("无法读取中心线。\n"); return; }
                    centerPts = SurveyUtils.ExtractVertices(curve, tr);
                    if (centerPts.Count < 2) { ed.WriteMessage("中心线顶点不足。\n"); return; }
                    segLens = SurveyUtils.SegmentLengths(centerPts);
                    totalLen = segLens.Sum();
                    if (totalLen <= 0) { ed.WriteMessage("中心线长度无效。\n"); return; }

                    // 读闭合范围线
                    var boundary = tr.GetObject(perBoundary.ObjectId, OpenMode.ForRead) as Polyline;
                    if (boundary == null || !boundary.Closed)
                    {
                        ed.WriteMessage("范围线必须闭合。\n");
                        return;
                    }

                    // 自动收集范围内的三维线/多段线/直线 ObjectId
                    var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                    var btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                    foreach (ObjectId id in btr)
                    {
                        if (id == per.ObjectId || id == perBoundary.ObjectId) continue;
                        var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (ent == null) continue;

                        if (ent is Polyline || ent is Polyline3d || ent is Line)
                        {
                            var c = ent as Curve;
                            if (c != null && IsInsideOrCross(boundary, c))
                                terrainIds.Add(id);
                        }
                    }

                    // 绘制截线
                    SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);
                    int stationCount = (int)(totalLen / interval);

                    for (int i = 0; i <= stationCount; i++)
                    {
                        double chainage = Math.Min(i * interval, totalLen);
                        var stationPt = SurveyUtils.InterpolateAlong(centerPts, segLens, chainage);

                        double cAhead = Math.Min(chainage + 0.1, totalLen);
                        double cBehind = Math.Max(chainage - 0.1, 0);
                        var ptAhead = SurveyUtils.InterpolateAlong(centerPts, segLens, cAhead);
                        var ptBehind = SurveyUtils.InterpolateAlong(centerPts, segLens, cBehind);
                        var tangent = ptAhead - ptBehind;
                        if (tangent.Length < 1e-9) continue;
                        tangent = tangent / tangent.Length;

                        var perp = new Vector3d(-tangent.Y, tangent.X, 0);

                        // 截线
                        var leftPt = stationPt + perp * halfLen;
                        var rightPt = stationPt - perp * halfLen;
                        var cutLine = new Line(leftPt, rightPt);
                        cutLine.Layer = CutLineLayer;
                        cutLine.ColorIndex = 1;
                        SurveyUtils.AddEntityToModelSpace(db, tr, cutLine);

                        stations.Add((i + 1, chainage, stationPt, perp));
                    }

                    tr.Commit();
                }

                ed.WriteMessage($"自动识别 {terrainIds.Count} 条地形线，共 {stations.Count} 条截线\n");

                // ====== 第二阶段：求交 + 绘制断面图（同一事务内操作ObjectId） ======
                var allSections = new List<SectionData>();
                double allMinZ = double.MaxValue, allMaxZ = double.MinValue;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var st in stations)
                    {
                        var leftPt = st.pt + st.perp * halfLen;
                        var rightPt = st.pt - st.perp * halfLen;

                        var sectionPts = new List<SectionPoint>();
                        // 截面线投影到XY平面(Z=0)，与地形线的XY投影求交
                        var flatLeft = new Point3d(leftPt.X, leftPt.Y, 0);
                        var flatRight = new Point3d(rightPt.X, rightPt.Y, 0);
                        using (var sectionLine = new Line(flatLeft, flatRight))
                        {
                            foreach (ObjectId tid in terrainIds)
                            {
                                var terrain = tr.GetObject(tid, OpenMode.ForRead) as Curve;
                                if (terrain == null) continue;

                                try
                                {
                                    // 构建地形线的XY平面投影（Z=0）用于求交
                                    using (var flatTerrain = MakeFlatCurve(terrain, tr))
                                    {
                                        if (flatTerrain == null) continue;
                                        var intPts = new Point3dCollection();
                                        sectionLine.IntersectWith(flatTerrain, Intersect.OnBothOperands, intPts, IntPtr.Zero, IntPtr.Zero);
                                        foreach (Point3d xyPt in intPts)
                                        {
                                            // 从原地形线获取该XY位置的真实高程
                                            var realPt = terrain.GetClosestPointTo(xyPt, false);
                                            var vec = xyPt - new Point3d(st.pt.X, st.pt.Y, 0);
                                            double offset = vec.DotProduct(st.perp);
                                            sectionPts.Add(new SectionPoint { Offset = offset, Elevation = realPt.Z });
                                            if (realPt.Z < allMinZ) allMinZ = realPt.Z;
                                            if (realPt.Z > allMaxZ) allMaxZ = realPt.Z;
                                        }
                                    }
                                }
                                catch { }
                            }
                        }

                        sectionPts.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                        allSections.Add(new SectionData
                        {
                            Index = st.index,
                            Chainage = st.chainage,
                            Points = sectionPts
                        });
                    }

                    // 高程范围
                    if (allMinZ > allMaxZ) { allMinZ = 0; allMaxZ = 10; }
                    double zRange = allMaxZ - allMinZ;
                    if (zRange < 1.0) zRange = 10.0;
                    double zPad = zRange * 0.2;
                    double gridBaseZ = Math.Floor((allMinZ - zPad) / 5) * 5;
                    double gridTopZ = Math.Ceiling((allMaxZ + zPad) / 5) * 5;

                    // 1:1 绘制
                    double baseX = insertPt.X;
                    double baseY = insertPt.Y;
                    double chartWidth = cutLength;
                    double chartHeight = gridTopZ - gridBaseZ;
                    double textH = Math.Max(1.0, chartHeight * 0.03);
                    double sectionHeight = chartHeight + textH * 5;
                    double sectionGap = textH * 3;

                    ed.WriteMessage($"\n绘制断面: 插入点=({baseX:F1},{baseY:F1}), 图宽={chartWidth:F1}, 图高={chartHeight:F1}, 截面数={allSections.Count}\n");

                    SurveyUtils.EnsureLayer(db, tr, SectionLayer, 2);

                    int basex1 = (int)baseX;
                    for (int si = 0; si < allSections.Count; si++)
                    {
                       
                            
                        int row = si/10;
                        baseX = basex1 + row  * chartWidth * 1.2;// 超过10个截面时换行    
                        var sec = allSections[si];
                        double secBaseY = baseY + si * (sectionHeight + sectionGap)-row * 10* (sectionHeight + sectionGap);

                        // 水平网格线
                        double zStep = GetNiceStep(gridTopZ - gridBaseZ, 6);
                        for (double z = gridBaseZ; z <= gridTopZ + 1e-9; z += zStep)
                        {
                            double y = secBaseY + (z - gridBaseZ);
                            short color = (Math.Abs(z % (zStep * 5)) < 1e-9) ? (short)5 : (short)8;
                            AddLine2D(db, tr, baseX, y, baseX + chartWidth, y, SectionLayer, color);
                        }

                        // 垂直网格线
                        double offStep = GetNiceStep(halfLen, 5);
                        for (double off = -halfLen; off <= halfLen + 1e-9; off += offStep)
                        {
                            double x = baseX + (off + halfLen);
                            AddLine2D(db, tr, x, secBaseY, x, secBaseY + chartHeight, SectionLayer, 8);
                        }

                        // 边框
                        AddLine2D(db, tr, baseX, secBaseY, baseX + chartWidth, secBaseY, SectionLayer, 7);
                        AddLine2D(db, tr, baseX + chartWidth, secBaseY, baseX + chartWidth, secBaseY + chartHeight, SectionLayer, 7);
                        AddLine2D(db, tr, baseX + chartWidth, secBaseY + chartHeight, baseX, secBaseY + chartHeight, SectionLayer, 7);
                        AddLine2D(db, tr, baseX, secBaseY + chartHeight, baseX, secBaseY, SectionLayer, 7);

                        // 地面线（多段线）

                       

                        var pts = sec.Points;
                        List<Point2d> intPts = new List<Point2d>();
                        List<Point2d> newList = new List<Point2d>();
                        if (pts.Count == 2)
                        {
                            for (int i = 0; i < pts.Count; i++)
                            {
                                double x = baseX + pts[i].Offset + halfLen;
                                double y = secBaseY + (pts[i].Elevation - gridBaseZ);
                                //List<Point2d> intPts = new List<Point2d>();
                                intPts.Add(new Point2d(x, y));
                            }

                            var pl = CreatePline(intPts);
                            pl.Layer = SectionLayer;
                            pl.ColorIndex = 2;
                            SurveyUtils.AddEntityToModelSpace(db, tr, pl);
                        }


                        if (pts.Count >= 3 )
                        {

                            for (int i = 0; i < pts.Count; i++)
                            {
                                double x = baseX + pts[i].Offset + halfLen;
                                double y = secBaseY + (pts[i].Elevation - gridBaseZ);
                                //List<Point2d> intPts = new List<Point2d>();
                                intPts.Add(new Point2d(x, y));
                            }

                            newList = GreedyConnectPoints(intPts);
                            var pl = CreatePline(newList);
                            pl.Layer = SectionLayer;
                            pl.ColorIndex = 2;
                            pl.Closed=true;
                            SurveyUtils.AddEntityToModelSpace(db, tr, pl);
                        }
                        // 标题（左下角外）
                        var title = new DBText
                        {
                            Position = new Point3d(baseX, secBaseY - textH * 1.5, 0),
                            Height = textH,
                            TextString = $"截面{sec.Index}  K{sec.Chainage / 1000.0:F3}  里程{sec.Chainage:F1}m",
                            Layer = SectionLayer,
                            ColorIndex = 7,
                            HorizontalMode = TextHorizontalMode.TextLeft,
                            VerticalMode = TextVerticalMode.TextBase
                        };
                        SurveyUtils.AddEntityToModelSpace(db, tr, title);










                        // 中心线标记
                        double centerX = baseX + halfLen;
                        AddLine2D(db, tr, centerX, secBaseY + chartHeight + textH * 0.3, centerX, secBaseY - textH * 0.3, SectionLayer, 2);
                    }

                    tr.Commit();
                }

                ed.WriteMessage($"\n断面图绘制完成: {allSections.Count} 个截面\n");

            }


            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }


        }



        [CommandMethod("DMT1")]
        public void DrawSectiona()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 1. 选择中心线
                var peo = new PromptEntityOptions("\n请选择中心线(多段线/三维多段线): ");
                peo.SetRejectMessage("必须选择多段线或三维多段线。\n");
                peo.AddAllowedClass(typeof(Polyline), true);
                peo.AddAllowedClass(typeof(Polyline3d), true);
                var per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK) return;

                // 2. 切割间距
                var pdoInterval = new PromptDoubleOptions("\n截面间距(米) <10>: ") { DefaultValue = 10.0 };
                var pdrInterval = ed.GetDouble(pdoInterval);
                if (pdrInterval.Status != PromptStatus.OK) return;
                double interval = pdrInterval.Value;

                // 3. 截线长度
                var pdoLen = new PromptDoubleOptions("截线长度(米) <50>: ") { DefaultValue = 50.0 };
                var pdrLen = ed.GetDouble(pdoLen);
                if (pdrLen.Status != PromptStatus.OK) return;
                double cutLength = pdrLen.Value;

                // 4. 选择闭合范围线
                var peoBoundary = new PromptEntityOptions("\n请选择闭合范围线(多段线): ");
                peoBoundary.SetRejectMessage("必须选择闭合多段线。\n");
                peoBoundary.AddAllowedClass(typeof(Polyline), true);
                var perBoundary = ed.GetEntity(peoBoundary);
                if (perBoundary.Status != PromptStatus.OK) return;

                // 5. 插入点
                var ppo = new PromptPointOptions("\n请指定断面图左下角插入点: ");
                var ppr = ed.GetPoint(ppo);
                if (ppr.Status != PromptStatus.OK) return;
                Point3d insertPt = ppr.Value;

                double halfLen = cutLength / 2.0;

                // ====== 第一阶段：读中心线、收集地形ObjectId、绘制截线 ======
                List<Point3d> centerPts;
                List<double> segLens;
                double totalLen;
                var terrainIds = new List<ObjectId>();
                var stations = new List<(int index, double chainage, Point3d pt, Vector3d perp)>();

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    // 读中心线
                    var curve = tr.GetObject(per.ObjectId, OpenMode.ForRead) as Curve;
                    if (curve == null) { ed.WriteMessage("无法读取中心线。\n"); return; }
                    centerPts = SurveyUtils.ExtractVertices(curve, tr);
                    if (centerPts.Count < 2) { ed.WriteMessage("中心线顶点不足。\n"); return; }
                    segLens = SurveyUtils.SegmentLengths(centerPts);
                    totalLen = segLens.Sum();
                    if (totalLen <= 0) { ed.WriteMessage("中心线长度无效。\n"); return; }

                    // 读闭合范围线
                    var boundary = tr.GetObject(perBoundary.ObjectId, OpenMode.ForRead) as Polyline;
                    if (boundary == null || !boundary.Closed)
                    {
                        ed.WriteMessage("范围线必须闭合。\n");
                        return;
                    }

                    // 自动收集范围内的三维线/多段线/直线 ObjectId
                    var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                    var btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                    foreach (ObjectId id in btr)
                    {
                        if (id == per.ObjectId || id == perBoundary.ObjectId) continue;
                        var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (ent == null) continue;

                        if (ent is Polyline || ent is Polyline3d || ent is Line)
                        {
                            var c = ent as Curve;
                            if (c != null && IsInsideOrCross(boundary, c))
                                terrainIds.Add(id);
                        }
                    }

                    // 绘制截线
                    SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);
                    int stationCount = (int)(totalLen / interval);

                    for (int i = 0; i <= stationCount; i++)
                    {
                        double chainage = Math.Min(i * interval, totalLen);
                        var stationPt = SurveyUtils.InterpolateAlong(centerPts, segLens, chainage);

                        double cAhead = Math.Min(chainage + 0.1, totalLen);
                        double cBehind = Math.Max(chainage - 0.1, 0);
                        var ptAhead = SurveyUtils.InterpolateAlong(centerPts, segLens, cAhead);
                        var ptBehind = SurveyUtils.InterpolateAlong(centerPts, segLens, cBehind);
                        var tangent = ptAhead - ptBehind;
                        if (tangent.Length < 1e-9) continue;
                        tangent = tangent / tangent.Length;

                        var perp = new Vector3d(-tangent.Y, tangent.X, 0);

                        // 截线
                        var leftPt = stationPt + perp * halfLen;
                        var rightPt = stationPt - perp * halfLen;
                        var cutLine = new Line(leftPt, rightPt);
                        cutLine.Layer = CutLineLayer;
                        cutLine.ColorIndex = 1;
                        SurveyUtils.AddEntityToModelSpace(db, tr, cutLine);

                        stations.Add((i + 1, chainage, stationPt, perp));
                    }

                    tr.Commit();
                }

                ed.WriteMessage($"自动识别 {terrainIds.Count} 条地形线，共 {stations.Count} 条截线\n");

                // ====== 第二阶段：求交 + 绘制断面图（同一事务内操作ObjectId） ======
                var allSections = new List<SectionData>();
                double allMinZ = double.MaxValue, allMaxZ = double.MinValue;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var st in stations)
                    {
                        var leftPt = st.pt + st.perp * halfLen;
                        var rightPt = st.pt - st.perp * halfLen;

                        var sectionPts = new List<SectionPoint>();
                        // 截面线投影到XY平面(Z=0)，与地形线的XY投影求交
                        var flatLeft = new Point3d(leftPt.X, leftPt.Y, 0);
                        var flatRight = new Point3d(rightPt.X, rightPt.Y, 0);
                        using (var sectionLine = new Line(flatLeft, flatRight))
                        {
                            foreach (ObjectId tid in terrainIds)
                            {
                                var terrain = tr.GetObject(tid, OpenMode.ForRead) as Curve;
                                if (terrain == null) continue;

                                try
                                {
                                    // 构建地形线的XY平面投影（Z=0）用于求交
                                    using (var flatTerrain = MakeFlatCurve(terrain, tr))
                                    {
                                        if (flatTerrain == null) continue;
                                        var intPts = new Point3dCollection();
                                        sectionLine.IntersectWith(flatTerrain, Intersect.OnBothOperands, intPts, IntPtr.Zero, IntPtr.Zero);
                                        foreach (Point3d xyPt in intPts)
                                        {
                                            // 从原地形线获取该XY位置的真实高程
                                            var realPt = terrain.GetClosestPointTo(xyPt, false);
                                            var vec = xyPt - new Point3d(st.pt.X, st.pt.Y, 0);
                                            double offset = vec.DotProduct(st.perp);
                                            sectionPts.Add(new SectionPoint { Offset = offset, Elevation = realPt.Z });
                                            if (realPt.Z < allMinZ) allMinZ = realPt.Z;
                                            if (realPt.Z > allMaxZ) allMaxZ = realPt.Z;
                                        }
                                    }
                                }
                                catch { }
                            }
                        }

                        sectionPts.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                        allSections.Add(new SectionData
                        {
                            Index = st.index,
                            Chainage = st.chainage,
                            Points = sectionPts
                        });
                    }

                    // 高程范围
                    if (allMinZ > allMaxZ) { allMinZ = 0; allMaxZ = 10; }
                    double zRange = allMaxZ - allMinZ;
                    if (zRange < 1.0) zRange = 10.0;
                    double zPad = zRange * 0.2;
                    double gridBaseZ = Math.Floor((allMinZ - zPad) / 5) * 5;
                    double gridTopZ = Math.Ceiling((allMaxZ + zPad) / 5) * 5;

                    // 1:1 绘制
                    double baseX = insertPt.X;
                    double baseY = insertPt.Y;
                    double chartWidth = cutLength;
                    double chartHeight = gridTopZ - gridBaseZ;
                    double textH = Math.Max(1.0, chartHeight * 0.03);
                    double sectionHeight = chartHeight + textH * 5;
                    double sectionGap = textH * 3;

                    ed.WriteMessage($"\n绘制断面: 插入点=({baseX:F1},{baseY:F1}), 图宽={chartWidth:F1}, 图高={chartHeight:F1}, 截面数={allSections.Count}\n");

                    SurveyUtils.EnsureLayer(db, tr, SectionLayer, 2);

                    int basex1 = (int)baseX;
                    for (int si = 0; si < allSections.Count; si++)
                    {


                        int row = si / 10;
                        baseX = basex1 + row * chartWidth * 1.2;// 超过10个截面时换行    
                        var sec = allSections[si];
                        double secBaseY = baseY + si * (sectionHeight + sectionGap) - row * 10 * (sectionHeight + sectionGap);

                        // 水平网格线
                        double zStep = GetNiceStep(gridTopZ - gridBaseZ, 6);
                        for (double z = gridBaseZ; z <= gridTopZ + 1e-9; z += zStep)
                        {
                            double y = secBaseY + (z - gridBaseZ);
                            short color = (Math.Abs(z % (zStep * 5)) < 1e-9) ? (short)5 : (short)8;
                            AddLine2D(db, tr, baseX, y, baseX + chartWidth, y, SectionLayer, color);
                        }

                        // 垂直网格线
                        double offStep = GetNiceStep(halfLen, 5);
                        for (double off = -halfLen; off <= halfLen + 1e-9; off += offStep)
                        {
                            double x = baseX + (off + halfLen);
                            AddLine2D(db, tr, x, secBaseY, x, secBaseY + chartHeight, SectionLayer, 8);
                        }

                        // 边框
                        AddLine2D(db, tr, baseX, secBaseY, baseX + chartWidth, secBaseY, SectionLayer, 7);
                        AddLine2D(db, tr, baseX + chartWidth, secBaseY, baseX + chartWidth, secBaseY + chartHeight, SectionLayer, 7);
                        AddLine2D(db, tr, baseX + chartWidth, secBaseY + chartHeight, baseX, secBaseY + chartHeight, SectionLayer, 7);
                        AddLine2D(db, tr, baseX, secBaseY + chartHeight, baseX, secBaseY, SectionLayer, 7);

                        // 地面线（多段线）



                        var pts = sec.Points;
                        List<Point2d> intPts = new List<Point2d>();
                        List<Point2d> newList = new List<Point2d>();
                        if (pts.Count == 2)
                        {
                            for (int i = 0; i < pts.Count; i++)
                            {
                                double x = baseX + pts[i].Offset + halfLen;
                                double y = secBaseY + (pts[i].Elevation - gridBaseZ);
                                //List<Point2d> intPts = new List<Point2d>();
                                intPts.Add(new Point2d(x, y));
                            }

                            var pl = CreatePline(intPts);
                            pl.Layer = SectionLayer;
                            pl.ColorIndex = 2;
                            SurveyUtils.AddEntityToModelSpace(db, tr, pl);
                        }


                        if (pts.Count >= 3)
                        {

                            for (int i = 0; i < pts.Count; i++)
                            {
                                double x = baseX + pts[i].Offset + halfLen;
                                double y = secBaseY + (pts[i].Elevation - gridBaseZ);
                                //List<Point2d> intPts = new List<Point2d>();
                                intPts.Add(new Point2d(x, y));
                            }

                            newList = SortPointsByGreedy(intPts);
                            var pl = CreatePline(newList);
                            pl.Layer = SectionLayer;
                            pl.ColorIndex = 2;
                            pl.Closed = true;
                            SurveyUtils.AddEntityToModelSpace(db, tr, pl);
                        }
                        // 标题（左下角外）
                        var title = new DBText
                        {
                            Position = new Point3d(baseX, secBaseY - textH * 1.5, 0),
                            Height = textH,
                            TextString = $"截面{sec.Index}  K{sec.Chainage / 1000.0:F3}  里程{sec.Chainage:F1}m",
                            Layer = SectionLayer,
                            ColorIndex = 7,
                            HorizontalMode = TextHorizontalMode.TextLeft,
                            VerticalMode = TextVerticalMode.TextBase
                        };
                        SurveyUtils.AddEntityToModelSpace(db, tr, title);










                        // 中心线标记
                        double centerX = baseX + halfLen;
                        AddLine2D(db, tr, centerX, secBaseY + chartHeight + textH * 0.3, centerX, secBaseY - textH * 0.3, SectionLayer, 2);
                    }

                    tr.Commit();
                }

                ed.WriteMessage($"\n断面图绘制完成: {allSections.Count} 个截面\n");

            }


            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }


        }




        [CommandMethod("Volclc")]
        public void Volclc()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;
            Editor ed = doc.Editor;
            List<PolylineInfo> plid= new List<PolylineInfo>();
            plid = SelectClosedPolylines(db, ed);
            
            if (plid.Count == 0)
            {
                ed.WriteMessage("\n未选择任何闭合多段线。\n");
                return;
            }
            var pdoInterval = new PromptDoubleOptions("\n截面间距(米) <10>: ") { DefaultValue = 10.0 };
            var pdrInterval = ed.GetDouble(pdoInterval);
            if (pdrInterval.Status != PromptStatus.OK) return;
            double interval = pdrInterval.Value;
            var ppo = new PromptPointOptions("\n请指定计算表左下角插入点: ");
            var ppr = ed.GetPoint(ppo);
            if (ppr.Status != PromptStatus.OK) return;
            Point3d insertPt = ppr.Value;
            CreateAreaTable(interval,insertPt, plid, ed, db);




        }
        


        /// <summary>
        /// 选择闭合多段线并生成面积表格
        /// </summary>
      
        public void CreateAreaTable( double a,Point3d insert , List<PolylineInfo> polyInfos, Editor ed, Database db)
        {
            //Document doc = Application.DocumentManager.MdiActiveDocument;
            //Database db = doc.Database;
            //Editor ed = doc.Editor;      
            // 创建表格
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                // 创建表格对象
                Table table = new Table();
                table.SetDatabaseDefaults();

                // 设置表格样式
                table.TableStyle = db.Tablestyle;

                // 表格尺寸设置
                int numRows = polyInfos.Count + 3;  // +1标题行 +1表头行
                int numCols = 3;  // 序号、面积、体积
                table.SetSize(numRows, numCols);

                // 设置行高和列宽
                table.SetRowHeight(3);  // 默认行高
                table.SetColumnWidth(80);  // 默认列宽

                // 设置标题行
                table.Rows[0].Height = 8;
                table.Columns[0].Width = 40;   // 序号列
                table.Columns[1].Width = 100;  // 面积列
                table.Columns[2].Width = 100;  // 体积列

                // 合并标题行单元格
                CellRange titleRange = CellRange.Create(table, 0, 0, 0, numCols - 1);
                table.MergeCells(titleRange);

                // 设置标题
                table.Cells[0, 0].TextString = "体积统计表";
                table.Cells[0, 0].TextHeight = 5;
                table.Cells[0, 0].Alignment = CellAlignment.MiddleCenter;

                // 设置表头
                string[] headers = { "序号", "面积(m²)", "体积" };
                for (int col = 0; col < headers.Length; col++)
                {
                    table.Cells[1, col].TextString = headers[col];
                    table.Cells[1, col].TextHeight = 3.5;
                    table.Cells[1, col].Alignment = CellAlignment.MiddleCenter;
                    table.Cells[1, col].BackgroundColor = Autodesk.AutoCAD.Colors.Color.FromRgb(200, 200, 200);
                }

                // 填充数据
                double totalArea = 0;
                for (int i = 0; i <= polyInfos.Count; i++)
                {

                    int rowIndex = i + 2;  // 数据从第3行开始

                    if (i == polyInfos.Count)
                    {
                        table.Cells[rowIndex, 0].TextString = "总计";
                        table.Cells[rowIndex, 0].Alignment = CellAlignment.MiddleCenter;
                        table.Cells[rowIndex, 1].TextString = "";
                        table.Cells[rowIndex, 2].TextString = totalArea.ToString("F3");
                        break;
                    }
                    var info = polyInfos[i];
                    

                    table.Cells[rowIndex, 0].TextString = (i + 1).ToString();
                    table.Cells[rowIndex, 0].Alignment = CellAlignment.MiddleCenter;

                    
                    table.Cells[rowIndex, 1].TextString = info.Area.ToString("F3");
                    table.Cells[rowIndex, 1].Alignment = CellAlignment.MiddleRight;
                    //table.Cells[rowIndex, 2].DataType = CellDataType.Double;
                //tble.Cells[rowIndex, 1].DataFormat = "0.000";

                  // if(i== 0|| i== polyInfos.Count-1) {a=a/2; }//如果是第一个或最后一个多段线，认为是边界线，体积取一半

                    table.Cells[rowIndex, 2].TextString = (info.Area * a).ToString("F3"); // 体积=面积*厚度，单位转换为立方米
                    table.Cells[rowIndex, 2].Alignment = CellAlignment.MiddleCenter;

                    totalArea += info.Area * a;

                    // 设置行高
                    table.Rows[rowIndex].Height = 4;
                }

                // 添加汇总行（如果需要）
                // 可以在最后添加一行总计

                // 设置表格位置
                table.Position = insert;

                // 添加到模型空间
                btr.AppendEntity(table);
                tr.AddNewlyCreatedDBObject(table, true);

                tr.Commit();

                ed.WriteMessage($"\n表格创建成功！共统计 {polyInfos.Count} 条截面线，总积: {totalArea:F3} m²");
            }
        }

        /// <summary>
        /// 选择闭合多段线
        /// </summary>
        public List<PolylineInfo> SelectClosedPolylines(Database db ,Editor ed)
        {
            //Document doc = Application.DocumentManager.MdiActiveDocument;
            //Database db = doc.Database;
            //Editor ed = doc.Editor;
            List<PolylineInfo> polyInfos = new List<PolylineInfo>();

            // 创建过滤器
            TypedValue[] filterList = new TypedValue[]
            {
            new TypedValue((int)DxfCode.Operator, "<OR"),
            new TypedValue((int)DxfCode.Start, "LWPOLYLINE"),
            new TypedValue((int)DxfCode.Start, "POLYLINE"),
            new TypedValue((int)DxfCode.Operator, "OR>")
            };

            SelectionFilter filter = new SelectionFilter(filterList);
            PromptSelectionResult selResult = ed.GetSelection(filter);

            if (selResult.Status != PromptStatus.OK)
                return polyInfos;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (SelectedObject selObj in selResult.Value)
                {
                    DBObject obj = tr.GetObject(selObj.ObjectId, OpenMode.ForRead);

                    if (obj is Polyline polyline && polyline.Closed)
                    {
                        polyInfos.Add(new PolylineInfo
                        {
                            Id = selObj.ObjectId,
                            Area = polyline.Area,                        
                            Closed = polyline.Closed
                        });
                    }
                }
                tr.Commit();
            }

            return polyInfos;
        }

        /// <summary>
        /// 多段线信息类
        /// </summary>
        public class PolylineInfo
        {
            public ObjectId Id { get; set; }
            public double Area { get; set; }         
            public bool Closed { get; set; }
        }


        public static Polyline CreatePline(List<Point2d> pts)
        {
            Polyline pl = new Polyline();
            for (int i = 0; i < pts.Count; i++)
            {
                // 多段线顶点：X,Y，凸度0
                pl.AddVertexAt(i, pts[i], 0, 0, 0);
            }
            return pl;
        }



        /// <summary>
        /// 获取点集中的最左下角点
        /// </summary>
        public static Point2d GetLeftBottomPoint(List<Point2d> pts)
        {
            Point2d start = pts[0];
            foreach (var p in pts)
            {
                if (p.X < start.X || (Math.Abs(p.X - start.X) < Tolerance.Global.EqualPoint && p.Y < start.Y))
                    start = p;
            }
            return start;
        }

        /// <summary>
        /// 计算两点间距离
        /// </summary>
        public static double Distance(Point2d a, Point2d b)
        {
            double dx = a.X - b.X;
            double dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// 计算三点形成的角度（点O为顶点，OA和OB的夹角）
        /// </summary>
        

        /// <summary>
        /// 选择下一个最佳点：动态容差，距离相近时优先选择角度最大的点
        /// </summary>
        private static int SelectBestNextPoint(Point2d current, bool hasPrevious, Point2d previous,
            List<Point2d> allPts, bool[] visited)
        {
            // 1. 收集所有未访问点及其距离
            var candidates = new List<(int index, double distance)>();
            for (int i = 0; i < allPts.Count; i++)
            {
                if (visited[i]) continue;
                double dist = SurveyUtils.Distance(current, allPts[i]);
                candidates.Add((i, dist));
            }

            if (candidates.Count == 0) return -1;
            if (candidates.Count == 1) return candidates[0].index;

            // 2. 按距离从小到大排序
            candidates.Sort((a, b) => a.distance.CompareTo(b.distance));

            double minDist = candidates[0].distance;

            // 3. 动态容差 = 最小距离 × 0.2
            double dynamicTolerance = minDist * ToleranceCoefficient;

            // 确保容差至少为0.1，避免minDist很小时容差过小
            if (dynamicTolerance < 0.1)
                dynamicTolerance = 0.1;

            // 4. 收集距离在容差范围内的所有候选点
            var closePoints = new List<int>();
            foreach (var c in candidates)
            {
                if (c.distance <= minDist + dynamicTolerance)
                    closePoints.Add(c.index);
                else
                    break; // 因为已按距离排序，后面只会更远
            }

            // 5. 在候选点中选择最佳点
            if (closePoints.Count == 1)
            {
                return closePoints[0];
            }
            else
            {
                if (hasPrevious)
                {
                    // 有前驱点：在相近距离的点中选择角度最大的
                    double maxAngle = -1;
                    int bestIndex = closePoints[0];

                    foreach (int idx in closePoints)
                    {
                        double angle =SurveyUtils.GetAngle(current, previous, allPts[idx]);
                        if (angle > maxAngle)
                        {
                            maxAngle = angle;
                            bestIndex = idx;
                        }
                    }
                    return bestIndex;
                }
                else
                {
                    // 没有前驱点：选择最近的点
                    return closePoints[0];
                }
            }
        }

        /// <summary>
        /// 贪心算法就近连接散点（带角度优化和急转弯检测）
        /// </summary>
        public static List<Point2d> GreedyConnectPoints(List<Point2d> sourcePoints)
        {
            if (sourcePoints.Count <= 1)
                return new List<Point2d>(sourcePoints);

            // 复制点集并标记访问状态
            List<Point2d> allPts = new List<Point2d>(sourcePoints);
            bool[] visited = new bool[allPts.Count];
            List<Point2d> result = new List<Point2d>();

            // 从最左下点开始
            Point2d current = GetLeftBottomPoint(allPts);
            int curIndex = FindPointIndex(allPts, current);

            visited[curIndex] = true;
            result.Add(current);

            // 贪心迭代
            while (result.Count < allPts.Count)
            {
                // 判断是否有前一个点
                bool hasPrevious = result.Count >= 2;
                Point2d previous = hasPrevious ? result[result.Count - 2] : Point2d.Origin;

                // 选择下一个最佳点
                int nextIndex = SelectBestNextPoint(current, hasPrevious, previous, allPts, visited);

                if (nextIndex == -1) break;

                // 检查是否形成急转弯（角度小于80度）
                if (hasPrevious && result.Count >= 2)
                {
                    double angle = SurveyUtils.GetAngle(current, previous, allPts[nextIndex]);
                    if (angle < 45)
                    {
                        // 如果形成急转弯，尝试找其他角度更大的点
                        int alternativeIndex = FindAlternativePoint(current, previous, allPts, visited, nextIndex);
                        if (alternativeIndex != -1)
                        {
                            nextIndex = alternativeIndex;
                        }
                        // 如果找不到替代点，仍然使用当前点（避免死循环）
                    }
                }

                // 更新当前点
                current = allPts[nextIndex];
                visited[nextIndex] = true;
                result.Add(current);
            }

            return result;
        }

        /// <summary>
        /// 寻找替代点（避开急转弯）
        /// </summary>
        private static int FindAlternativePoint(Point2d current, Point2d previous,
            List<Point2d> allPts, bool[] visited, int excludedIndex)
        {
            int bestIndex = -1;
            double bestScore = double.MaxValue;

            for (int i = 0; i < allPts.Count; i++)
            {
                if (visited[i] || i == excludedIndex) continue;

                double angle = SurveyUtils.GetAngle(current, previous, allPts[i]);

                // 只考虑角度大于等于80度的点
                if (angle >= 45)
                {
                    double dist = Distance(current, allPts[i]);

                    // 综合评分：距离权重0.7，角度权重0.3（角度越大越好）
                    double score = dist * 0.7 + (180 - angle) * 0.3;

                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestIndex = i;
                    }
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// 在点列表中查找匹配的点索引
        /// </summary>
        private static int FindPointIndex(List<Point2d> pts, Point2d target)
        {
            for (int i = 0; i < pts.Count; i++)
            {
                if (Math.Abs(pts[i].X - target.X) < Tolerance.Global.EqualPoint &&
                    Math.Abs(pts[i].Y - target.Y) < Tolerance.Global.EqualPoint)
                {
                    return i;
                }
            }
            return 0; // 容错返回
        }

        /// <summary>
        /// 创建多段线
        /// </summary>
        public static void CreatePolyline(List<Point2d> pts, bool isClosed = false, double lineWidth = 0.0)
        {
            if (pts == null || pts.Count < 2)
                return;

            Database db = HostApplicationServices.WorkingDatabase;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                BlockTableRecord mSpace = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite) as BlockTableRecord;

                Polyline pline = new Polyline
                {
                    ConstantWidth = lineWidth
                };

                foreach (Point2d pt in pts)
                {
                    pline.AddVertexAt(pline.NumberOfVertices,
                        new Point2d(pt.X, pt.Y), 0.0, lineWidth, lineWidth);
                }

                pline.Closed = isClosed;

                mSpace.AppendEntity(pline);
                tr.AddNewlyCreatedDBObject(pline, true);
                tr.Commit();
            }
        }

        private bool IsInsideOrCross(Polyline boundary, Curve c)
        {
            try
            {
                var intPts = new Point3dCollection();
                boundary.IntersectWith(c, Intersect.OnBothOperands, intPts, IntPtr.Zero, IntPtr.Zero);
                if (intPts.Count > 0) return true;

                var ext = c.GeometricExtents;
                var midPt = new Point3d(
                    (ext.MinPoint.X + ext.MaxPoint.X) / 2,
                    (ext.MinPoint.Y + ext.MaxPoint.Y) / 2,
                    0);
                return IsPointInPolyline(boundary, midPt);
            }
            catch
            {
                return false;
            }
        }

        private bool IsPointInPolyline(Polyline pl, Point3d pt)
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

        // 构建曲线XY平面投影副本（Z置0），用于求平面交点
        private Curve MakeFlatCurve(Curve c, Transaction tr)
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
            if (c is Polyline3d pl3d)
            {
                var pts = new Point3dCollection();
                foreach (ObjectId vId in pl3d)
                {
                    var v = tr.GetObject(vId, OpenMode.ForRead) as PolylineVertex3d;
                    if (v != null) pts.Add(new Point3d(v.Position.X, v.Position.Y, 0));
                }
                if (pts.Count >= 2)
                    return new Polyline3d(Poly3dType.SimplePoly, pts, pl3d.Closed);
                return null;
            }
            if (c is Line ln)
            {
                return new Line(
                    new Point3d(ln.StartPoint.X, ln.StartPoint.Y, 0),
                    new Point3d(ln.EndPoint.X, ln.EndPoint.Y, 0));
            }
            return null;
        }

        private void AddLine2D(Database db, Transaction tr, double x1, double y1, double x2, double y2, string layer, short color)
        {
            var ln = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
            ln.Layer = layer;
            ln.ColorIndex = color;
            SurveyUtils.AddEntityToModelSpace(db, tr, ln);
        }

        private double GetNiceStep(double range, int targetTicks)
        {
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

        private class SectionPoint
        {
            public double Offset;
            public double Elevation;
        }

        private class SectionData
        {
            public int Index;
            public double Chainage;
            public List<SectionPoint> Points;
        }


        /// <summary>
        /// 贪心算法排序点列表（最近邻策略）
        /// </summary>
        /// <param name="points">原始点列表</param>
        /// <param name="startPoint">起始点（可选，不指定则使用第一个点）</param>
        /// <returns>排序后的点列表</returns>
        public static List<Point2d> SortPointsByGreedy(List<Point2d> points, Point2d? startPoint = null)
        {
            if (points == null || points.Count == 0)
                return new List<Point2d>();

            if (points.Count == 1)
                return new List<Point2d> { points[0] };

            // 创建待处理点集的副本
            List<Point2d> remaining = new List<Point2d>(points);
            List<Point2d> sorted = new List<Point2d>();

            // 确定起始点
            Point2d current = startPoint ?? points[0];
            sorted.Add(current);
            remaining.Remove(current);

            // 贪心选择：每次都选最近的点
            while (remaining.Count > 0)
            {
                // 找距离当前点最近的点
                Point2d nearest = remaining[0];
                double minDist = SurveyUtils.DistanceSquared(current,nearest);

                for (int i = 1; i < remaining.Count; i++)
                {
                    double dist = SurveyUtils.DistanceSquared(current,remaining[i]);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        nearest = remaining[i];
                    }
                    
                }
            
                // 移到已排序列表
                sorted.Add(nearest);
                remaining.Remove(nearest);
                current = nearest;
            }

            return sorted;
        }












    }
}
