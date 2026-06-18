using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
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
        private static bool closeSection = true;
        private static int ColorIndex = 1;
        #endregion

        #region 设置命令
        /// <summary>
        /// 断面图参数设置
        /// </summary>
        [CommandMethod("DMTSETTING")]
        public void Drawset()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            try
            {
                // 获取是否闭合
                PromptIntegerOptions pIntOpts = new PromptIntegerOptions("\n输入是否闭合 (0-否 / 1-是): ");
                pIntOpts.LowerLimit = 0;
                pIntOpts.UpperLimit = 1;
                pIntOpts.DefaultValue = 0;

                PromptIntegerResult pIntRes = ed.GetInteger(pIntOpts);
                if (pIntRes.Status != PromptStatus.OK) return;
                closeSection = (pIntRes.Value == 1);

                ed.WriteMessage($"\n断面线闭合: {(closeSection ? "是" : "否")}");

                // 设置断面图颜色
                PromptIntegerOptions colorOpts = new PromptIntegerOptions("\n输入颜色索引 (1-255): ");
                colorOpts.LowerLimit = 1;
                colorOpts.UpperLimit = 255;
                colorOpts.DefaultValue = 2;  // 默认白色/黑色
                colorOpts.UseDefaultValue = true;

                PromptIntegerResult colorRes = ed.GetInteger(colorOpts);
                if (colorRes.Status != PromptStatus.OK) return;
                ColorIndex = colorRes.Value;

                ed.WriteMessage($"\n断面图颜色索引: {ColorIndex}");

                // 如果需要颜色名称提示
                string colorName = GetColorName(ColorIndex);
                ed.WriteMessage($" ({colorName})");
            }
            catch (Exception ex)
            {
                ed.WriteMessage($"设置时发生错误: {ex.Message}");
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
                var sectionData = CalculateSectionData(terrainData, parameters);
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
        [CommandMethod("CCDM")]
        public void CCDM()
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
                var sectionData = CalculateSectionData(terrainData, parameters);
                if (sectionData == null || sectionData.Count == 0) return;


                //断面绘制
                //DrawSectionGraphics(sectionData, parameters);
                // 计算高程范围

                double allMinZ = double.MaxValue, allMaxZ = double.MinValue;
                foreach (var sec in sectionData)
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
                ed.WriteMessage($"\n总断面数: {sectionData.Count}");
                ed.WriteMessage($"\n高程范围: {gridBaseZ:F1} - {gridTopZ:F1}");

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    SurveyUtils.EnsureLayer(db, tr, SectionLayer, 2);
                    SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);

                    int baseXStart = (int)baseX;
                    for (int si = 0; si < sectionData.Count; si++)
                    {
                        int row = si / columnsPerRow;
                        double currentBaseX = baseXStart + row * chartWidth * 1.2;
                        var sec = sectionData[si];
                        double secBaseY = baseY + si * (sectionHeight + sectionGap) - row * columnsPerRow * (sectionHeight + sectionGap);

                        // 绘制网格
                        DrawGrid(db, tr, currentBaseX, secBaseY, chartWidth, chartHeight, gridBaseZ, gridTopZ, parameters.HalfLength);

                        // 绘制地面线

                        DrawGroundLinea(db, tr, sec, currentBaseX, secBaseY, parameters.HalfLength, gridBaseZ);


                        // 绘制标题
                        DrawTitle(db, tr, sec, currentBaseX, secBaseY, textH);

                        // 绘制中心线标记
                        DrawCenterMark(db, tr, currentBaseX, secBaseY, chartHeight, parameters.HalfLength, textH);
                    }

                    tr.Commit();
                }

                ed.WriteMessage($"\n断面图绘制完成！");
           
                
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
        /// <summary>
        /// 计算断面数据（同时绘制截线）
        /// </summary>
        private List<SectionData> CalculateSectionData(TerrainData terrainData, DrawingParameters parameters)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            var allSections = new List<SectionData>();
            var stations = new List<StationInfo>();
            double halfLen = parameters.HalfLength;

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
                if (tangent.Length < 1e-9) continue;
                tangent = tangent / tangent.Length;

                var perp = new Vector3d(-tangent.Y, tangent.X, 0);

                stations.Add(new StationInfo
                {
                    Index = i + 1,
                    Chainage = chainage,
                    Point = stationPt,
                    Perp = perp
                });
            }

            // 计算每个断面的交点并绘制截线
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                // 确保截线图层存在
                SurveyUtils.EnsureLayer(db, tr, CutLineLayer, 1);

                // 获取模型空间
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                foreach (var st in stations)
                {
                    var sectionPts = new List<SectionPoint>();
                    var leftPt = st.Point + st.Perp * halfLen;
                    var rightPt = st.Point - st.Perp * halfLen;

                    var flatLeft = new Point3d(leftPt.X, leftPt.Y, 0);
                    var flatRight = new Point3d(rightPt.X, rightPt.Y, 0);

                    // 绘制截线（添加到模型空间）
                    var cutLine = new Line(flatLeft, flatRight);
                    cutLine.Layer = CutLineLayer;
                    cutLine.ColorIndex = 1; // 红色
                    cutLine.LineWeight = LineWeight.LineWeight018;

                    // 添加截线到模型空间
                    btr.AppendEntity(cutLine);
                    tr.AddNewlyCreatedDBObject(cutLine, true);

                    // 可选：在截线两端添加小圆标记
                    //double markerRadius = halfLen * 0.01; // 标记大小
                    //var leftMarker = new Circle(flatLeft, Vector3d.ZAxis, markerRadius);
                    //leftMarker.Layer = CutLineLayer;
                    //leftMarker.ColorIndex = 2; // 黄色
                    //btr.AppendEntity(leftMarker);
                    //tr.AddNewlyCreatedDBObject(leftMarker, true);

                    //var rightMarker = new Circle(flatRight, Vector3d.ZAxis, markerRadius);
                    //rightMarker.Layer = CutLineLayer;
                    //rightMarker.ColorIndex = 2; // 黄色
                    //btr.AppendEntity(rightMarker);
                    //tr.AddNewlyCreatedDBObject(rightMarker, true);

                    // 计算交点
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
                                        var realPt = terrain.GetClosestPointTo(xyPt, false);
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
                    sectionPts.Sort((a, b) => a.Offset.CompareTo(b.Offset));

                    // 去除重复点
                    var uniquePoints = new List<SectionPoint>();
                    for (int i = 0; i < sectionPts.Count; i++)
                    {
                        
                            uniquePoints.Add(sectionPts[i]);
                        
                    }

                    allSections.Add(new SectionData
                    {
                        Index = st.Index,
                        Chainage = st.Chainage,
                        Points = uniquePoints
                    });
                }

                tr.Commit();
            }

            ed.WriteMessage($"\n已绘制 {stations.Count} 条截线");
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
                    double currentBaseX = baseXStart + row * chartWidth * 1.2;
                    var sec = sections[si];
                    double secBaseY = baseY + si * (sectionHeight + sectionGap) - row * columnsPerRow * (sectionHeight + sectionGap);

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
            if (points.Count < 2) return;

            // 按偏移量排序
            var sortedPoints = points.OrderBy(p => p.Offset).ToList();

            // 创建多段线
            var pl = new Polyline();
            for (int i = 0; i < sortedPoints.Count; i++)
            {
                double x = baseX + sortedPoints[i].Offset + halfLen;
                double y = baseY + (sortedPoints[i].Elevation - gridBaseZ);
                pl.AddVertexAt(i, new Point2d(x, y), 0, 0, 0);
            }

            pl.Closed = closeSection;
            pl.Layer = SectionLayer;
            pl.ColorIndex = ColorIndex;
            SurveyUtils.AddEntityToModelSpace(db, tr, pl);
        }

        private void DrawGroundLinea(Database db, Transaction tr, SectionData section,
                                  double baseX, double baseY, double halfLen, double gridBaseZ)

        {
            var points = section.Points;
            if (points.Count < 2) return;
            List<Point2d> ptList = new List<Point2d>();
            for (int i = 0; i < points.Count; i++)
            {
                double x = baseX + points[i].Offset + halfLen;
                double y = baseY + (points[i].Elevation - gridBaseZ);
                ptList.Add(new Point2d(x, y));
            }
            var sortedPoints = SortByAngle(ptList);
            var pl = new Polyline();
            for (int i = 0; i < sortedPoints.Count; i++)
            {
                
                pl.AddVertexAt(i, sortedPoints[i], 0, 0, 0);
            }

            pl.Closed = closeSection;
            pl.Layer = SectionLayer;
            pl.ColorIndex =  ColorIndex;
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
        // 颜色名称辅助方法
        private string GetColorName(int colorIndex)
        {
            switch (colorIndex)
            {
                case 1: return "红色";
                case 2: return "黄色";
                case 3: return "绿色";
                case 4: return "青色";
                case 5: return "蓝色";
                case 6: return "品红";
                case 7: return "白色/黑色";
                case 8: return "深灰色";
                case 9: return "浅灰色";
                default: return "自定义颜色";
            }
        }
        /// <summary>
        /// 按极角排序（围绕质心）
        /// </summary>
        private List<Point2d> SortByAngle(List<Point2d> points)
        {
            if (points.Count < 3)
                return points;

            // 计算质心
            var centroid = CalculateCentroid(points);

            // 按极角排序
            return points.OrderBy(p =>
            {
                double angle = Math.Atan2(p.Y - centroid.Y, p.X - centroid.X);
                return angle;
            }).ToList();
        }
        /// <summary>
        /// 计算质心
        /// </summary>
        private Point2d CalculateCentroid(List<Point2d> points)
        {
            if (points.Count == 0)
                return new Point2d(0, 0);

            double cx = points.Average(p => p.X);
            double cy = points.Average(p => p.Y);
            return new Point2d(cx, cy);
        }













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