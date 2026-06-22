using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime;
using Exception = Autodesk.AutoCAD.Runtime.Exception;

namespace 测绘插件
{
    /// <summary>
    /// 断面图绘制主类
    /// </summary>
    public class 绘制断面图
    {
        #region 常量定义
        private const string SectionLayer = "DMZJ";
        private const string CutLineLayer = "DMJX";
        #endregion

        #region 设置命令
        /// <summary>
        /// 断面图参数设置
        /// </summary>
        [CommandMethod("DMTSETTING")]
        public void Drawset()
        {
            /// <summary>
            /// 断面图参数设置命令
            /// </summary>

            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                Editor ed = doc.Editor;
                var settings = SectionSettings.Instance;

                try
                {
                    ed.WriteMessage("\n╔════════════════════════════════════════════════╗");
                    ed.WriteMessage("\n║                    SETTING                     ║");
                    ed.WriteMessage("\n╚════════════════════════════════════════════════╝\n");


                    // ============================================================
                    // 1. 是否闭合断面
                    // ============================================================
                    PromptIntegerOptions pIntOpts = new PromptIntegerOptions("\n[1] 断面是否闭合 (0-否 / 1-是): ")
                    {
                        LowerLimit = 0,
                        UpperLimit = 1,
                        DefaultValue = settings.CloseSection ? 1 : 0
                    };
                    PromptIntegerResult pIntRes = ed.GetInteger(pIntOpts);
                    if (pIntRes.Status == PromptStatus.OK)
                        settings.CloseSection = (pIntRes.Value == 1);
                    else if (pIntRes.Status == PromptStatus.Cancel)
                        return;

                    // ============================================================
                    // 2. 是否显示截线标注
                    // ============================================================
                    PromptIntegerOptions pIntOpts1 = new PromptIntegerOptions("\n[2] 显示截线标注 (0-否 / 1-是): ")
                    {
                        LowerLimit = 0,
                        UpperLimit = 1,
                        DefaultValue = settings.ShowCutLineLabel ? 1 : 0
                    };
                    PromptIntegerResult pIntRes1 = ed.GetInteger(pIntOpts1);
                    if (pIntRes1.Status == PromptStatus.OK)
                        settings.ShowCutLineLabel = (pIntRes1.Value == 1);
                    else if (pIntRes1.Status == PromptStatus.Cancel)
                        return;
                    // ============================================================
                    // 3. 是否注记高程
                    // ============================================================
                    PromptIntegerOptions pIntOptsHeight = new PromptIntegerOptions("\n[3] 注记高程 (0-否 / 1-是): ")
                    {
                        LowerLimit = 0,
                        UpperLimit = 1,
                        DefaultValue = settings.ShowHeight ? 1 : 0
                    };
                    PromptIntegerResult pIntResHeight = ed.GetInteger(pIntOptsHeight);
                    if (pIntResHeight.Status == PromptStatus.OK)
                        settings.ShowHeight = (pIntResHeight.Value == 1);
                    else if (pIntResHeight.Status == PromptStatus.Cancel)
                        return;

                    // ============================================================
                    // 4. 地面线颜色
                    // ============================================================
                    PromptIntegerOptions pIntOptsColor = new PromptIntegerOptions(
                        "\n[4] 断面线颜色索引:\n" +
                        "    1-红色  2-黄色  3-绿色  4-青色\n" +
                        "    5-蓝色  6-洋红  7-白色\n" +
                        "    选择 <1-7>: ")
                    {
                        LowerLimit = 1,
                        UpperLimit = 7,
                        DefaultValue = settings.CutLineColor
                    };
                    PromptIntegerResult pIntResColor = ed.GetInteger(pIntOptsColor);
                    if (pIntResColor.Status == PromptStatus.OK)
                        settings.CutLineColor = pIntResColor.Value;
                    else if (pIntResColor.Status == PromptStatus.Cancel)
                        return;

                    // ============================================================
                    // 5. 绘图方式
                    // ============================================================
                    PromptIntegerOptions pIntOptsDrawType = new PromptIntegerOptions(
                    "\n[5] 选择绘图方式:\n" +
                    "    1-按距离排序\n" +
                    "    2-按极角排序\n" +
                    "    选择 <1-2>: ")
                    {
                        LowerLimit = 1,
                        UpperLimit = 2,
                        DefaultValue = settings.DrawType == DrawType.Distance ? 1 : 2
                    };
                    PromptIntegerResult pIntResDrawType = ed.GetInteger(pIntOptsDrawType);
                    if (pIntResDrawType.Status == PromptStatus.OK)
                    {
                        settings.DrawType = pIntResDrawType.Value == 1 ? DrawType.Distance : DrawType.Angle;
                    }
                    else if (pIntResDrawType.Status == PromptStatus.Cancel)
                        return;
                    // ============================================================
                    // 保存设置
                    // ============================================================
                    settings.SaveSettings();

                    // ============================================================
                    // 显示当前设置
                    // ============================================================
                    ShowCurrentSettings(ed);

                    ed.WriteMessage("\n✅ 设置已保存！");
                }
                catch (Exception ex)
                {
                    ed.WriteMessage($"\n❌ 设置时发生错误: {ex.Message}");
                    ed.WriteMessage($"\n错误详情: {ex.StackTrace}");
                }
            }

        }
        #endregion

        #region 主绘制命令
        /// <summary>
        /// 绘制断面图（主命令）
        /// </summary>
        [CommandMethod("DMT")]
        public void DrawSection()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 1. 获取绘制参数
                var parameters = GetDrawingParameters(ed, db);
                if (parameters == null) return;

                // 2. 收集地形数据
                var terrainData = CollectTerrainData(parameters, ed, db);
                if (terrainData == null) return;

                // 3. 计算断面数据
                var sectionData = CalculateSectionData(terrainData, parameters, db);
                if (sectionData == null || sectionData.Count == 0) return;

                // 4. 绘制断面图
                DrawSectionGraphics(sectionData, parameters);
            }
            catch (Exception ex)
            {
                ed.WriteMessage($"\n绘制断面图时发生错误: {ex.Message}");
                ed.WriteMessage($"\n错误详情: {ex.StackTrace}");
            }
        }
        #endregion

        #region 参数获取
        /// <summary>
        /// 获取绘制参数
        /// </summary>
        private DrawingParameters GetDrawingParameters(Editor ed, Database db)
        {
            var parameters = new DrawingParameters();

            // 1. 选择中心线
            var peo = new PromptEntityOptions("\n请选择中心线(多段线/三维多段线): ");
            peo.SetRejectMessage("必须选择多段线或三维多段线。\n");
            peo.AddAllowedClass(typeof(Polyline), true);
            peo.AddAllowedClass(typeof(Polyline3d), true);
            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return null;
            parameters.CenterLineId = per.ObjectId;

            // 2. 切割间距
            var pdoInterval = new PromptDoubleOptions("\n截面间距(米) <10>: ") { DefaultValue = 10.0 };
            var pdrInterval = ed.GetDouble(pdoInterval);
            if (pdrInterval.Status != PromptStatus.OK) return null;
            parameters.Interval = pdrInterval.Value;

            // 3. 截线长度
            var pdoLen = new PromptDoubleOptions("截线长度(米) <50>: ") { DefaultValue = 50.0 };
            var pdrLen = ed.GetDouble(pdoLen);
            if (pdrLen.Status != PromptStatus.OK) return null;
            parameters.CutLength = pdrLen.Value;
            parameters.HalfLength = parameters.CutLength / 2.0;

            // 4. 选择闭合范围线
            var peoBoundary = new PromptEntityOptions("\n请选择闭合范围线(多段线): ");
            peoBoundary.SetRejectMessage("必须选择闭合多段线。\n");
            peoBoundary.AddAllowedClass(typeof(Polyline), true);
            var perBoundary = ed.GetEntity(peoBoundary);
            if (perBoundary.Status != PromptStatus.OK) return null;
            parameters.BoundaryId = perBoundary.ObjectId;

            // 5. 插入点
            var ppo = new PromptPointOptions("\n请指定断面图左下角插入点: ");
            var ppr = ed.GetPoint(ppo);
            if (ppr.Status != PromptStatus.OK) return null;
            parameters.InsertPoint = ppr.Value;

            return parameters;
        }
        #endregion

        #region 数据收集
        /// <summary>
        /// 收集地形数据
        /// </summary>
        private TerrainData CollectTerrainData(DrawingParameters parameters, Editor ed, Database db)
        {
            var data = new TerrainData();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                // 读取中心线
                var curve = tr.GetObject(parameters.CenterLineId, OpenMode.ForRead) as Curve;
                if (curve == null)
                {
                    ed.WriteMessage("无法读取中心线。\n");
                    return null;
                }

                data.CenterPoints = SurveyUtils.ExtractVertices(curve, tr);
                if (data.CenterPoints.Count < 2)
                {
                    ed.WriteMessage("中心线顶点不足。\n");
                    return null;
                }

                data.SegmentLengths = SurveyUtils.SegmentLengths(data.CenterPoints);
                data.TotalLength = data.SegmentLengths.Sum();
                if (data.TotalLength <= 0)
                {
                    ed.WriteMessage("中心线长度无效。\n");
                    return null;
                }

                // 读取闭合范围线
                var boundary = tr.GetObject(parameters.BoundaryId, OpenMode.ForRead) as Polyline;
                if (boundary == null || !boundary.Closed)
                {
                    ed.WriteMessage("范围线必须闭合。\n");
                    return null;
                }

                // 自动收集范围内的地形线
                var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                var btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                foreach (ObjectId id in btr)
                {
                    if (id == parameters.CenterLineId || id == parameters.BoundaryId) continue;
                    var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;

                    if (ent is Polyline || ent is Polyline3d || ent is Line)
                    {
                        var c = ent as Curve;
                        if (c != null && IsInsideOrCross(boundary, c))
                            data.TerrainIds.Add(id);
                    }
                }

                tr.Commit();
            }

            ed.WriteMessage($"\n自动识别 {data.TerrainIds.Count} 条地形线");
            return data;
        }

        /// <summary>
        /// 计算断面数据
        /// </summary>
        private List<SectionData> CalculateSectionData(TerrainData terrainData, DrawingParameters parameters, Database db)
        {
            var allSections = new List<SectionData>();
            var stations = new List<StationInfo>();
            double halfLen = parameters.HalfLength;
            var Settings = SectionSettings.Instance;
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            // 生成测站
            int stationCount = (int)(terrainData.TotalLength / parameters.Interval);
            for (int i = 0; i <= stationCount; i++)
            {
                double chainage = Math.Min(i * parameters.Interval, terrainData.TotalLength);
                var stationPt = SurveyUtils.InterpolateAlong(terrainData.CenterPoints, terrainData.SegmentLengths, chainage);

                double cAhead = Math.Min(chainage + 0.1, terrainData.TotalLength);
                double cBehind = Math.Max(chainage - 0.1, 0);
                var ptAhead = SurveyUtils.InterpolateAlong(terrainData.CenterPoints, terrainData.SegmentLengths, cAhead);
                var ptBehind = SurveyUtils.InterpolateAlong(terrainData.CenterPoints, terrainData.SegmentLengths, cBehind);
                var tangent = ptAhead - ptBehind;
                // 用2D长度归一化，确保垂线在XY平面为单位向量
                double tangentLen2D = Math.Sqrt(tangent.X * tangent.X + tangent.Y * tangent.Y);
                if (tangentLen2D < 1e-9) continue;

                var perp = new Vector3d(-tangent.Y / tangentLen2D, tangent.X / tangentLen2D, 0);

                stations.Add(new StationInfo
                {
                    Index = i + 1,
                    Chainage = chainage,
                    Point = stationPt,
                    Perp = perp
                });

                ed.WriteMessage($"\n测站数量 {stationCount}: 计算进度{i})");
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);


                // 为每个测站绘制截线
                foreach (var st in stations)
                {
                    var leftPt = st.Point + st.Perp * halfLen;
                    var rightPt = st.Point - st.Perp * halfLen;
                    if (Settings.ShowCutLineLabel)
                        DrawCutLinesWithLabels(db, tr, leftPt, rightPt, st);
                    else
                    {
                        // 创建截线（三维线，保持Z坐标）
                        var cutLine = new Line(leftPt, rightPt);
                        cutLine.Layer = CutLineLayer;
                        cutLine.ColorIndex = 1;  // 红色

                        // 添加截线到模型空间
                        SurveyUtils.AddEntityToModelSpace(db, tr, cutLine);
                    }


                }











                // 计算每个断面的交点

                foreach (var st in stations)
                {
                    var sectionPts = new List<SectionPoint>();
                    var leftPt = st.Point + st.Perp * halfLen;
                    var rightPt = st.Point - st.Perp * halfLen;

                    var flatLeft = new Point3d(leftPt.X, leftPt.Y, 0);
                    var flatRight = new Point3d(rightPt.X, rightPt.Y, 0);

                    using (var sectionLine = new Line(flatLeft, flatRight))
                    {
                        foreach (ObjectId tid in terrainData.TerrainIds)
                        {
                            var terrain = tr.GetObject(tid, OpenMode.ForRead) as Curve;
                            if (terrain == null) continue;

                            try
                            {
                                using (var flatTerrain = SurveyUtils.MakeFlatCurve(terrain, tr))
                                {
                                    if (flatTerrain == null) continue;
                                    var intPts = new Point3dCollection();
                                    sectionLine.IntersectWith(flatTerrain, Intersect.OnBothOperands, intPts, IntPtr.Zero, IntPtr.Zero);

                                    foreach (Point3d xyPt in intPts)
                                    {
                                        // 通过平面曲线参数获取3D高程，避免GetClosestPointTo的Z偏差
                                        Point3d realPt;
                                        if (terrain is Line line3D)
                                        {
                                            double dx = line3D.EndPoint.X - line3D.StartPoint.X;
                                            double dy = line3D.EndPoint.Y - line3D.StartPoint.Y;
                                            double len2DSq = dx * dx + dy * dy;
                                            if (len2DSq < 1e-12)
                                                realPt = line3D.StartPoint;
                                            else
                                            {
                                                double t = ((xyPt.X - line3D.StartPoint.X) * dx
                                                           + (xyPt.Y - line3D.StartPoint.Y) * dy) / len2DSq;
                                                t = Math.Max(0, Math.Min(1, t));
                                                realPt = new Point3d(xyPt.X, xyPt.Y,
                                                    line3D.StartPoint.Z + t * (line3D.EndPoint.Z - line3D.StartPoint.Z));
                                            }
                                        }
                                        else
                                        {
                                            try
                                            {
                                                var flatPt = flatTerrain.GetClosestPointTo(xyPt, false);
                                                double flatParam = flatTerrain.GetParameterAtPoint(flatPt);
                                                realPt = terrain.GetPointAtParameter(flatParam);
                                            }
                                            catch
                                            {
                                                realPt = terrain.GetClosestPointTo(xyPt, false);
                                            }
                                        }

                                        var vec = xyPt - new Point3d(st.Point.X, st.Point.Y, 0);
                                        double offset = vec.DotProduct(st.Perp);
                                        sectionPts.Add(new SectionPoint
                                        {
                                            Offset = offset,
                                            Elevation = realPt.Z
                                        });
                                    }
                                }
                            }
                            catch { }
                        }
                    }


                    // 按偏移量排序
                    //sectionPts.Sort((a, b) => a.Offset.CompareTo(b.Offset));

                    // 去除重复点
                    //var uniquePoints = new List<SectionPoint>();
                    //for (int i = 0; i < sectionPts.Count; i++)
                    //{
                    //    if (i == 0 || Math.Abs(sectionPts[i].Offset - sectionPts[i - 1].Offset) > 0.001)
                    //    {
                    //        uniquePoints.Add(sectionPts[i]);
                    //    }
                    //}

                    allSections.Add(new SectionData
                    {
                        Index = st.Index,
                        Chainage = st.Chainage,
                        Points = sectionPts
                    });
                }
                tr.Commit();

            }

            return allSections;
        }
        #endregion

        #region 图形绘制
        /// <summary>
        /// 绘制断面图形
        /// </summary>
        private void DrawSectionGraphics(List<SectionData> sections, DrawingParameters parameters)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;
            Editor ed = doc.Editor;

            // 计算高程范围
            double allMinZ = double.MaxValue, allMaxZ = double.MinValue;
            foreach (var sec in sections)
            {
                foreach (var pt in sec.Points)
                {
                    if (pt.Elevation < allMinZ) allMinZ = pt.Elevation;
                    if (pt.Elevation > allMaxZ) allMaxZ = pt.Elevation;
                }
            }

            if (allMinZ > allMaxZ) { allMinZ = 0; allMaxZ = 10; }
            double zRange = allMaxZ - allMinZ;
            if (zRange < 1.0) zRange = 10.0;
            double zPad = zRange * 0.2;
            double gridBaseZ = Math.Floor((allMinZ - zPad) / 5) * 5;
            double gridTopZ = Math.Ceiling((allMaxZ + zPad) / 5) * 5;

            // 绘图参数
            double baseX = parameters.InsertPoint.X;
            double baseY = parameters.InsertPoint.Y;
            double chartWidth = parameters.CutLength;
            double chartHeight = gridTopZ - gridBaseZ;
            double textH = Math.Max(1.0, chartHeight * 0.03);
            double sectionHeight = chartHeight + textH * 5;
            double sectionGap = textH * 3;
            int columnsPerRow = 10;

            ed.WriteMessage($"\n开始绘制断面图...");
            ed.WriteMessage($"\n总断面数: {sections.Count}");
            ed.WriteMessage($"\n高程范围: {gridBaseZ:F1} - {gridTopZ:F1}");

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                SurveyUtils.EnsureLayer(db, tr, SectionLayer, 2);
                SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);

                int baseXStart = (int)baseX;
                for (int si = 0; si < sections.Count; si++)
                {

                    int row = si / columnsPerRow;
                    int col = si % columnsPerRow;
                    double currentBaseX = baseX + col * chartWidth * 1.2;
                    double secBaseY = baseY - row * (sectionHeight + sectionGap);
                    //int row = si / columnsPerRow;
                    //double currentBaseX = baseXStart + row * chartWidth * 1.2;
                    var sec = sections[si];
                    //double secBaseY = baseY + si * (sectionHeight + sectionGap) - row * columnsPerRow * (sectionHeight + sectionGap);

                    // 绘制网格
                    DrawGrid(db, tr, currentBaseX, secBaseY, chartWidth, chartHeight, gridBaseZ, gridTopZ, parameters.HalfLength);

                    // 绘制地面线
                    DrawGroundLine(db, tr, sec, currentBaseX, secBaseY, parameters.HalfLength, gridBaseZ);

                    // 绘制标题
                    DrawTitle(db, tr, sec, currentBaseX, secBaseY, textH);

                    // 绘制中心线标记
                    DrawCenterMark(db, tr, currentBaseX, secBaseY, chartHeight, parameters.HalfLength, textH);
                }

                tr.Commit();
            }

            ed.WriteMessage($"\n断面图绘制完成！");
        }

        /// <summary>
        /// 绘制网格
        /// </summary>
        private void DrawGrid(Database db, Transaction tr, double baseX, double baseY,
                            double chartWidth, double chartHeight, double gridBaseZ,
                            double gridTopZ, double halfLen)
        {
            // 水平网格线
            double zStep = SurveyUtils.GetNiceStep(gridTopZ - gridBaseZ, 6);
            for (double z = gridBaseZ; z <= gridTopZ + 1e-9; z += zStep)
            {
                double y = baseY + (z - gridBaseZ);
                short color = (Math.Abs(z % (zStep * 5)) < 1e-9) ? (short)5 : (short)8;
                SurveyUtils.AddLine(db, tr, baseX, y, baseX + chartWidth, y, SectionLayer, color);
            }

            // 垂直网格线
            double offStep = SurveyUtils.GetNiceStep(halfLen, 5);
            for (double off = -halfLen; off <= halfLen + 1e-9; off += offStep)
            {
                double x = baseX + (off + halfLen);
                SurveyUtils.AddLine(db, tr, x, baseY, x, baseY + chartHeight, SectionLayer, 8);
            }

            // 边框
            SurveyUtils.AddLine(db, tr, baseX, baseY, baseX + chartWidth, baseY, SectionLayer, 7);
            SurveyUtils.AddLine(db, tr, baseX + chartWidth, baseY, baseX + chartWidth, baseY + chartHeight, SectionLayer, 7);
            SurveyUtils.AddLine(db, tr, baseX + chartWidth, baseY + chartHeight, baseX, baseY + chartHeight, SectionLayer, 7);
            SurveyUtils.AddLine(db, tr, baseX, baseY + chartHeight, baseX, baseY, SectionLayer, 7);
        }

        /// <summary>
        /// 绘制地面线
        /// </summary>
        private void DrawGroundLine(Database db, Transaction tr, SectionData section,
                                  double baseX, double baseY, double halfLen, double gridBaseZ)
        {
            var points = section.Points;
            var Settings = SectionSettings.Instance;
            if (points.Count < 2) return;

            // 按偏移量排序
            //var sortedPoints = points.OrderBy(p => p.Offset).ToList();
            switch (Settings.DrawType)
            {
                case DrawType.Distance:
                    // 按偏移量排序
                    points.Sort((a, b) => a.Offset.CompareTo(b.Offset));
                    break;
                case DrawType.Angle:
                    double centerZ = points.Average(p => p.Elevation);

                    // 2. 执行极角排序
                    points.Sort((a, b) =>
                    {
                        // 3. 计算点a的极角
                        double angleA = Math.Atan2(a.Elevation - centerZ, a.Offset);
                        // 4. 计算点b的极角
                        double angleB = Math.Atan2(b.Elevation - centerZ, b.Offset);
                        // 5. 按角度排序
                        return angleA.CompareTo(angleB);
                    });
                    break;
            }


            // 创建多段线
            var pl = new Polyline();
            for (int i = 0; i < points.Count; i++)
            {
                double x = baseX + points[i].Offset + halfLen;
                double y = baseY + (points[i].Elevation - gridBaseZ);
                pl.AddVertexAt(i, new Point2d(x, y), 0, 0, 0);
                if (Settings.ShowHeight)
                {
                    // 添加高程文字
                    var txt = new DBText
                    {
                        Position = new Point3d(x, y - 0.5, 0),
                        Height = 0.3,
                        TextString = points[i].Elevation.ToString("F3"),
                        Layer = SectionLayer,
                        ColorIndex = 6,
                        HorizontalMode = TextHorizontalMode.TextLeft,
                        VerticalMode = TextVerticalMode.TextBase
                    };
                    SurveyUtils.AddEntityToModelSpace(db, tr, txt);
                }
            }

            pl.Closed = Settings.CloseSection;
            pl.Layer = SectionLayer;
            pl.ColorIndex = Settings.CutLineColor;
            SurveyUtils.AddEntityToModelSpace(db, tr, pl);
        }

        /// <summary>
        /// 绘制标题
        /// </summary>
        private void DrawTitle(Database db, Transaction tr, SectionData section,
                             double baseX, double baseY, double textHeight)
        {
            var title = new DBText
            {
                Position = new Point3d(baseX, baseY - textHeight * 1.5, 0),
                Height = textHeight,
                TextString = $"截面{section.Index}  K{section.Chainage / 1000.0:F3}  里程{section.Chainage:F1}m",
                Layer = SectionLayer,
                ColorIndex = 7,
                HorizontalMode = TextHorizontalMode.TextLeft,
                VerticalMode = TextVerticalMode.TextBase
            };
            SurveyUtils.AddEntityToModelSpace(db, tr, title);
        }

        /// <summary>
        /// 绘制中心线标记
        /// </summary>
        private void DrawCenterMark(Database db, Transaction tr, double baseX, double baseY,
                                  double chartHeight, double halfLen, double textHeight)
        {
            double centerX = baseX + halfLen;
            SurveyUtils.AddLine(db, tr, centerX, baseY + chartHeight + textHeight * 0.3,
                              centerX, baseY - textHeight * 0.3, SectionLayer, 2);
        }
        #endregion

        #region 辅助方法
        /// <summary>
        /// 判断曲线是否在范围内或与范围相交
        /// </summary>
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
                return SurveyUtils.IsPointInPolyline(boundary, midPt);
            }
            catch
            {
                return false;
            }
        }
        #endregion

        #region 体积计算
        /// <summary>
        /// 体积计算命令
        /// </summary>
        [CommandMethod("Volclc")]
        public void CalculateVolume()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;
            Editor ed = doc.Editor;

            try
            {
                // 选择闭合多段线
                var polylines = SelectClosedPolylines(ed, db);
                if (polylines.Count == 0)
                {
                    ed.WriteMessage("\n未选择任何闭合多段线。\n");
                    return;
                }

                // 获取间距
                var pdoInterval = new PromptDoubleOptions("\n截面间距(米) <10>: ") { DefaultValue = 10.0 };
                var pdrInterval = ed.GetDouble(pdoInterval);
                if (pdrInterval.Status != PromptStatus.OK) return;
                double interval = pdrInterval.Value;

                // 获取插入点
                var ppo = new PromptPointOptions("\n请指定计算表左下角插入点: ");
                var ppr = ed.GetPoint(ppo);
                if (ppr.Status != PromptStatus.OK) return;

                // 创建面积/体积表
                CreateVolumeTable(interval, ppr.Value, polylines);
            }
            catch (Exception ex)
            {
                ed.WriteMessage($"\n计算体积时发生错误: {ex.Message}");
            }
        }

        /// <summary>
        /// 选择闭合多段线
        /// </summary>
        private List<PolylineInfo> SelectClosedPolylines(Editor ed, Database db)
        {
            var polyInfos = new List<PolylineInfo>();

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
        /// 创建体积统计表
        /// </summary>
        private void CreateVolumeTable(double interval, Point3d insertPoint, List<PolylineInfo> polylines)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                Table table = new Table();
                table.SetDatabaseDefaults();
                table.TableStyle = db.Tablestyle;

                int numRows = polylines.Count + 3;
                int numCols = 4;  // 序号、面积、体积、累积体积
                table.SetSize(numRows, numCols);
                table.SetRowHeight(3);
                table.SetColumnWidth(80);

                // 设置标题
                table.Rows[0].Height = 8;
                table.Columns[0].Width = 40;
                table.Columns[1].Width = 100;
                table.Columns[2].Width = 100;
                table.Columns[3].Width = 100;

                CellRange titleRange = CellRange.Create(table, 0, 0, 0, numCols - 1);
                table.MergeCells(titleRange);
                table.Cells[0, 0].TextString = "体积统计表";
                table.Cells[0, 0].TextHeight = 5;
                table.Cells[0, 0].Alignment = CellAlignment.MiddleCenter;

                // 设置表头
                string[] headers = { "序号", "面积(m²)", "体积(m³)", "累积体积(m³)" };
                for (int col = 0; col < headers.Length; col++)
                {
                    table.Cells[1, col].TextString = headers[col];
                    table.Cells[1, col].TextHeight = 3.5;
                    table.Cells[1, col].Alignment = CellAlignment.MiddleCenter;
                    table.Cells[1, col].BackgroundColor = Autodesk.AutoCAD.Colors.Color.FromRgb(200, 200, 200);
                }

                // 填充数据
                double cumulativeVolume = 0;
                polylines.Reverse(); // 反转列表，使得序号从1开始对应最后一个多段线
                for (int i = 0; i < polylines.Count; i++)
                {
                    int rowIndex = i + 2;
                    var info = polylines[i];

                    // 计算体积（首尾截面取一半）
                    double volume = info.Area * interval;
                    if (i == 0 || i == polylines.Count - 1)
                        volume /= 2;

                    cumulativeVolume += volume;

                    table.Cells[rowIndex, 0].TextString = (i + 1).ToString();
                    table.Cells[rowIndex, 0].Alignment = CellAlignment.MiddleCenter;

                    table.Cells[rowIndex, 1].TextString = info.Area.ToString("F3");
                    table.Cells[rowIndex, 1].Alignment = CellAlignment.MiddleRight;

                    table.Cells[rowIndex, 2].TextString = volume.ToString("F3");
                    table.Cells[rowIndex, 2].Alignment = CellAlignment.MiddleRight;

                    table.Cells[rowIndex, 3].TextString = cumulativeVolume.ToString("F3");
                    table.Cells[rowIndex, 3].Alignment = CellAlignment.MiddleRight;

                    table.Rows[rowIndex].Height = 4;
                }

                // 汇总行
                int summaryRow = polylines.Count + 2;
                table.Cells[summaryRow, 0].TextString = "总计";
                table.Cells[summaryRow, 0].Alignment = CellAlignment.MiddleCenter;
                table.Cells[summaryRow, 1].TextString = "";
                table.Cells[summaryRow, 2].TextString = "";
                table.Cells[summaryRow, 3].TextString = cumulativeVolume.ToString("F3");
                table.Cells[summaryRow, 3].Alignment = CellAlignment.MiddleRight;

                table.Position = insertPoint;
                btr.AppendEntity(table);
                tr.AddNewlyCreatedDBObject(table, true);
                tr.Commit();
            }
        }


        /// <summary>
        /// 绘制截线（带标注信息）
        /// </summary>
        private void DrawCutLinesWithLabels(Database db, Transaction tr, Point3d leftPt, Point3d rightPt, StationInfo st)
        {
            // 确保截线图层存在
            //SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);

            // 创建标注图层
            //SurveyUtils.EnsureLayer(db, tr, "截线标注", 3);


            // 计算截线两端点
            //var leftPt = st.Point + st.Perp * halfLen;
            //var rightPt = st.Point - st.Perp * halfLen;

            // 1. 绘制截线
            var cutLine = new Line(leftPt, rightPt);
            cutLine.Layer = CutLineLayer;
            cutLine.ColorIndex = 1;
            SurveyUtils.AddEntityToModelSpace(db, tr, cutLine);

            // 2. 在截线两端添加小圆点标记
            DrawCircleMarker(db, tr, leftPt, 0.5, CutLineLayer, 2);
            DrawCircleMarker(db, tr, rightPt, 0.5, CutLineLayer, 2);

            // 3. 添加截线编号（在截线中点上方）


            var label = new DBText
            {
                Position = new Point3d(rightPt.X - 0.3, rightPt.Y - 0.3, leftPt.Z),
                Height = 0.3,
                TextString = $"{st.Index}",
                Layer = "DMJX",
                ColorIndex = 3,
                HorizontalMode = TextHorizontalMode.TextLeft,
                VerticalMode = TextVerticalMode.TextBase

            };
            SurveyUtils.AddEntityToModelSpace(db, tr, label);

            // 4. 添加里程标注（在截线端点处）
            var chainageLabel = new DBText
            {
                Position = new Point3d(leftPt.X + 0.3, leftPt.Y + 0.3, leftPt.Z),
                Height = 0.3,
                TextString = $"K{st.Chainage:F2}",
                Layer = "DMJX",
                ColorIndex = 3,
                HorizontalMode = TextHorizontalMode.TextLeft,
                VerticalMode = TextVerticalMode.TextBase
            };
            SurveyUtils.AddEntityToModelSpace(db, tr, chainageLabel);

        }

        /// <summary>
        /// 绘制圆点标记
        /// </summary>
        private void DrawCircleMarker(Database db, Transaction tr, Point3d center, double radius, string layer, short color)
        {
            // 创建圆
            var circle = new Circle(center, Vector3d.ZAxis, radius);
            circle.Layer = layer;
            circle.ColorIndex = color;
            SurveyUtils.AddEntityToModelSpace(db, tr, circle);

            // 填充圆（可选）
            // var hatch = new Hatch();
            // hatch.SetDatabaseDefaults();
            // hatch.Layer = layer;
            // hatch.ColorIndex = color;
            // hatch.AppendLoop(HatchLoopTypes.Default, new ObjectId[] { circle.ObjectId });
            // hatch.EvaluateHatch(true);
            // SurveyUtils.AddEntityToModelSpace(db, tr, hatch);
        }























        #endregion

        #region 内部类
        /// <summary>
        /// 绘制参数
        /// </summary>
        private class DrawingParameters
        {
            public ObjectId CenterLineId { get; set; }
            public ObjectId BoundaryId { get; set; }
            public double Interval { get; set; }
            public double CutLength { get; set; }
            public double HalfLength { get; set; }
            public Point3d InsertPoint { get; set; }
        }

        /// <summary>
        /// 地形数据
        /// </summary>
        private class TerrainData
        {
            public Database Database => Application.DocumentManager.MdiActiveDocument.Database;
            public List<Point3d> CenterPoints { get; set; } = new List<Point3d>();
            public List<double> SegmentLengths { get; set; } = new List<double>();
            public double TotalLength { get; set; }
            public List<ObjectId> TerrainIds { get; set; } = new List<ObjectId>();
        }

        /// <summary>
        /// 测站信息
        /// </summary>
        private class StationInfo
        {
            public int Index { get; set; }
            public double Chainage { get; set; }
            public Point3d Point { get; set; }
            public Vector3d Perp { get; set; }
        }

        /// <summary>
        /// 断面点
        /// </summary>
        private class SectionPoint
        {
            public double Offset { get; set; }
            public double Elevation { get; set; }
        }

        /// <summary>
        /// 断面数据
        /// </summary>
        private class SectionData
        {
            public int Index { get; set; }
            public double Chainage { get; set; }
            public List<SectionPoint> Points { get; set; } = new List<SectionPoint>();
        }
        /// <summary>
        /// 断面绘制参数
        /// </summary>
        public class SettingInfo
        {
            public bool CloseSection { get; set; }
            public bool ShowGrid { get; set; }
            public bool ShowHeight { get; set; }
            public int ColorIndex { get; set; }
            public int DrawType { get; set; }

            public SettingInfo(bool CloseSection, bool ShowGrid, bool ShowHeight, int ColorIndex, int DrawType)
            {
                this.CloseSection = CloseSection;
                this.ShowGrid = ShowGrid;
                this.ShowHeight = ShowHeight;
                this.ColorIndex = ColorIndex;
                this.DrawType = DrawType;
            }
        }

        /// <summary>
        /// 绘图方式枚举
        /// </summary>
        public enum DrawType
        {
            Distance = 1,  // 按距离排序
            Angle = 2      // 按极角排序
        }

        /// <summary>
        /// 断面图设置类（扩展）
        /// </summary>
        /// <summary>
        /// 断面图设置类（单例模式）
        /// </summary>
        public class SectionSettings
        {
            #region 私有字段
            private static SectionSettings _instance;
            private static readonly object _lock = new object();
            #endregion

            #region 属性      

            /// <summary>
            /// 是否闭合断面
            /// </summary>
            public bool CloseSection { get; set; } = true;

            /// <summary>
            /// 是否显示截线标注
            /// </summary>
            public bool ShowCutLineLabel { get; set; } = true;

            /// <summary>
            /// 是否注记高程
            /// </summary>
            public bool ShowHeight { get; set; } = true;

            /// <summary>
            /// 颜色索引 (1-红色, 2-黄色, 3-绿色, 4-青色, 5-蓝色, 6-洋红, 7-白色)
            /// </summary>
            public int CutLineColor { get; set; } = 1;

            /// <summary>
            /// 绘图方式 (按距离/按极角)
            /// </summary>
            public DrawType DrawType { get; set; } = DrawType.Distance;




            #endregion

            #region 单例模式
            /// <summary>
            /// 获取设置实例（单例）
            /// </summary>
            public static SectionSettings Instance
            {
                get
                {
                    if (_instance == null)
                    {
                        lock (_lock)
                        {
                            if (_instance == null)
                            {
                                _instance = new SectionSettings();
                                _instance.LoadSettings();
                            }
                        }
                    }
                    return _instance;
                }
            }

            /// <summary>
            /// 私有构造函数
            /// </summary>
            private SectionSettings()
            {
            }
            #endregion

            #region 保存和加载
            /// <summary>
            /// 保存设置到注册表
            /// </summary>
            public void SaveSettings()
            {
                try
                {
                    using (var regKey = Registry.CurrentUser.CreateSubKey(
                        @"Software\SurveyPlugin\SectionSettings"))
                    {
                        if (regKey != null)
                        {
                            ;
                            regKey.SetValue("CloseSection", CloseSection ? 1 : 0);
                            regKey.SetValue("ShowCutLineLabel", ShowCutLineLabel ? 1 : 0);
                            regKey.SetValue("ShowHeight", ShowHeight ? 1 : 0);
                            regKey.SetValue("CutLineColor", CutLineColor);
                            regKey.SetValue("DrawType", (int)DrawType);

                        }
                    }
                }
                catch
                {
                    // 忽略注册表保存错误
                }
            }

            /// <summary>
            /// 从注册表加载设置
            /// </summary>
            public void LoadSettings()
            {
                try
                {
                    using (var regKey = Registry.CurrentUser.OpenSubKey(
                        @"Software\SurveyPlugin\SectionSettings"))
                    {
                        if (regKey != null)
                        {

                            CloseSection = Convert.ToInt32(regKey.GetValue("CloseSection", 1)) == 1;
                            ShowCutLineLabel = Convert.ToInt32(regKey.GetValue("ShowCutLineLabel", 1)) == 1;
                            ShowHeight = Convert.ToInt32(regKey.GetValue("ShowHeight", 1)) == 1;
                            CutLineColor = Convert.ToInt32(regKey.GetValue("CutLineColor", 1));
                            DrawType = (DrawType)Convert.ToInt32(regKey.GetValue("DrawType", 1));

                        }
                    }
                }
                catch
                {
                    // 忽略注册表加载错误，使用默认值
                }
            }

            /// <summary>
            /// 重置为默认设置
            /// </summary>
            public void ResetToDefault()
            {

                CloseSection = true;
                ShowCutLineLabel = true;
                ShowHeight = true;
                CutLineColor = 1;
                DrawType = DrawType.Distance;
                SaveSettings();
            }
            #endregion

            #region 辅助方法
            /// <summary>
            /// 获取绘制模式描述
            /// </summary>

            /// <summary>
            /// 获取绘图方式描述
            /// </summary>
            public string GetDrawTypeDescription()
            {
                switch (DrawType)
                {
                    case DrawType.Distance:
                        return "按距离排序";
                    case DrawType.Angle:
                        return "按极角排序";
                    default:
                        return "未知";
                }
            }

            /// <summary>
            /// 获取颜色名称
            /// </summary>
            public string GetColorName()
            {
                switch (CutLineColor)
                {
                    case 1: return "红色";
                    case 2: return "黄色";
                    case 3: return "绿色";
                    case 4: return "青色";
                    case 5: return "蓝色";
                    case 6: return "洋红";
                    case 7: return "白色";
                    default: return "未知";
                }
            }

            /// <summary>
            /// 获取所有设置的字符串表示
            /// </summary>
            public override string ToString()
            {
                return $"CloseSection: {(CloseSection ? "是" : "否")}\n" +
                       $"ShowCutLineLabel: {(ShowCutLineLabel ? "是" : "否")}\n" +
                       $"ShowHeight: {(ShowHeight ? "是" : "否")}\n" +
                       $"CutLineColor: {GetColorName()}\n" +
                       $"DrawType: {GetDrawTypeDescription()}";

            }
            #endregion
        }

        #region 显示设置
        /// <summary>
        /// 显示当前所有设置
        /// </summary>
        private void ShowCurrentSettings(Editor ed)
        {
            var settings = SectionSettings.Instance;

            ed.WriteMessage("\n\n╔═══════════════════════════════════════════════════════╗");
            ed.WriteMessage("\n║                      SETTING                          ║");
            ed.WriteMessage("\n╠═══════════════════════════════════════════════════════╣");


            ed.WriteMessage($"\n║ 1. 断面闭合:           {(settings.CloseSection ? "是" : "否"),20}");
            ed.WriteMessage($"\n║ 2. 截线标注:           {(settings.ShowCutLineLabel ? "显示" : "隐藏"),20}");
            ed.WriteMessage($"\n║ 3. 注记高程:           {(settings.ShowHeight ? "注记" : "不注记"),20}");
            ed.WriteMessage($"\n║ 4. 断面颜色:           {settings.GetColorName(),20}");
            ed.WriteMessage($"\n║ 5. 绘图方式:           {settings.GetDrawTypeDescription(),20}");




            ed.WriteMessage("\n╚═══════════════════════════════════════════════════════╝\n");
        }

        /// <summary>
        /// 显示设置命令（快捷查看）
        /// </summary>
        [CommandMethod("DMTSHOW")]
        public void ShowSettings()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            ShowCurrentSettings(ed);
        }
        #endregion

        #region 重置设置
        /// <summary>
        /// 重置设置为默认值
        /// </summary>
        [CommandMethod("DMTRESET")]
        public void ResetSettings()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            var settings = SectionSettings.Instance;

            // 确认重置
            var pKeyOpts = new PromptKeywordOptions("\n确认重置所有设置为默认值? (Yes/No): ");
            pKeyOpts.Keywords.Add("Yes", "确认重置");
            pKeyOpts.Keywords.Add("No", "取消重置");
            pKeyOpts.Keywords.Default = "No";
            pKeyOpts.AllowNone = false;

            PromptResult pKeyRes = ed.GetKeywords(pKeyOpts);
            if (pKeyRes.Status != PromptStatus.OK || pKeyRes.StringResult != "Yes")
            {
                ed.WriteMessage("\n已取消重置。");
                return;
            }

            // 重置
            settings.ResetToDefault();
            ed.WriteMessage("\n✅ 已重置为默认设置！");
            ShowCurrentSettings(ed);
        }
        #endregion



        /// <summary>
        /// 多段线信息
        /// </summary>
        public class PolylineInfo
        {
            public ObjectId Id { get; set; }
            public double Area { get; set; }
            public bool Closed { get; set; }
        }
        #endregion
    }
}
