using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.Net.WebRequestMethods;

namespace 测绘插件
{
    public class 绘示坡线
    {
        private const string LayerName = "DMTZ";
        private static int _defaultScaleDenom = 500;
        private static double _defaultMapSpacingMm = 2.0;
        private static int short_line = 1; // 短示坡线长度（单位：米）

        [CommandMethod("SPX1")]
        public void DrawSlopeLines()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 1. 选择坡顶线
                var peo = new PromptEntityOptions("\n请选择第一条折线或三维折线(上部): ");
                peo.SetRejectMessage("必须选择折线或三维折线。\n");
                peo.AddAllowedClass(typeof(Polyline), true);
                peo.AddAllowedClass(typeof(Polyline3d), true);
                var per1 = ed.GetEntity(peo);
                if (per1.Status != PromptStatus.OK) return;

                // 2. 选择坡底线
                peo.Message = "\n请选择第二条折线或三维折线(下部): ";
                var per2 = ed.GetEntity(peo);
                if (per2.Status != PromptStatus.OK) return;

                if (per1.ObjectId == per2.ObjectId)
                {
                    ed.WriteMessage("\n两条线不能相同。\n");
                    return;
                }

                // 3. 输入分段数
                var pio = new PromptIntegerOptions("\n请输入分段数量(例如 10): ")
                {
                    DefaultValue = 10,
                    LowerLimit = 2
                };
                var pir = ed.GetInteger(pio);
                if (pir.Status != PromptStatus.OK) return;
                int divisions = pir.Value;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var curve1 = tr.GetObject(per1.ObjectId, OpenMode.ForRead) as Curve;
                    var curve2 = tr.GetObject(per2.ObjectId, OpenMode.ForRead) as Curve;

                    if (curve1 == null || curve2 == null)
                    {
                        ed.WriteMessage("\n所选对象必须为折线或三维折线。\n");
                        return;
                    }

                    // 提取顶点
                    var pts1 = SurveyUtils.ExtractVertices(curve1, tr);
                    var pts2 = SurveyUtils.ExtractVertices(curve2, tr);

                    if (pts1.Count < 2 || pts2.Count < 2)
                    {
                        ed.WriteMessage("\n折线顶点不足。\n");
                        return;
                    }

                    // 自动判断方向：确保起点相近
                    pts2 = AdjustDirection(pts1, pts2);

                    var segLens1 = SurveyUtils.SegmentLengths(pts1);
                    var segLens2 = SurveyUtils.SegmentLengths(pts2);
                    double len1 = segLens1.Sum();
                    double len2 = segLens2.Sum();

                    if (len1 <= 0 || len2 <= 0)
                    {
                        ed.WriteMessage("\n折线长度无效。\n");
                        return;
                    }

                    SurveyUtils.EnsureLayer(db, tr, LayerName);

                    int lineCount = 0;
                    for (int i = 1; i <= divisions; i++)
                    {
                        double frac = (double)i / (divisions + 1);
                        double d1 = frac * len1;
                        double d2 = frac * len2;

                        var p1 = SurveyUtils.InterpolateAlong(pts1, segLens1, d1);
                        var p2 = SurveyUtils.InterpolateAlong(pts2, segLens2, d2);

                        double dist = p1.DistanceTo(p2);

                        if (i % 2 != 0)
                        {
                            // 长示坡线：从坡顶到坡底
                            AddLine(db, tr, p1, p2);
                        }
                        else
                        {
                            // 短示坡线：从坡顶向下延伸 1/4 距离
                            var vec = (p2 - p1) * 0.25;
                            if (vec.Length > 1) // 确保短线不会过长
                                vec = vec.GetNormal() * short_line;
                            var ptShort = p1 + vec;
                            AddLine(db, tr, p1, ptShort);
                            
                        }
                        lineCount++;
                    }

                    tr.Commit();
                    ed.WriteMessage($"\n等分示坡线绘制完成，共 {lineCount} 条线");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n发生错误: {ex.Message}");
            }
        }


        [CommandMethod("SPXSETTING")]
        public void DrawSlopeSetting()
        {
            Editor ed = Application.DocumentManager.MdiActiveDocument.Editor;

            var pko = new PromptKeywordOptions(
                    $"\n当前参数：比例尺 1:{_defaultScaleDenom}，图纸间距 {_defaultMapSpacingMm}mm [设置参数(S)/开始选择] <开始选择>: ");
            pko.Keywords.Add("S");
            pko.AllowNone = true;
            var pkr = ed.GetKeywords(pko);
            if (pkr.Status == PromptStatus.OK && pkr.StringResult == "S")
            {
                // 设置比例尺
                var pioScale = new PromptIntegerOptions($"\n比例尺分母 <{_defaultScaleDenom}>: ")
                {
                    LowerLimit = 1,
                    UpperLimit = 100000
                };
                pioScale.DefaultValue = _defaultScaleDenom;
                var pirScale = ed.GetInteger(pioScale);
                if (pirScale.Status == PromptStatus.OK)
                    _defaultScaleDenom = pirScale.Value;

                // 设置图纸间距
                var pdoSpacing = new PromptDoubleOptions($"\n图纸间距(mm) <{_defaultMapSpacingMm}>: ");
                pdoSpacing.DefaultValue = _defaultMapSpacingMm;
                var pdrSpacing = ed.GetDouble(pdoSpacing);
                if (pdrSpacing.Status == PromptStatus.OK)
                    _defaultMapSpacingMm = pdrSpacing.Value;

                // 设置短示坡线长度
                var pioShort = new PromptIntegerOptions($"\n短示坡线长度(米) <{short_line}>: ")
                {
                    LowerLimit = 1,
                    UpperLimit = 10
                };
                pioShort.DefaultValue = short_line;
                var pirShort = ed.GetInteger(pioShort);
                if (pirShort.Status == PromptStatus.OK)
                    short_line = pirShort.Value;

            }
        }





        [CommandMethod("SPX2")]
        public void DrawSlopeIndicator()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 显示默认参数，提供修改选项


                // 计算实地间距
                double groundSpacing = _defaultMapSpacingMm / 1000.0 * _defaultScaleDenom;

                // 1. 选择坡顶线
                var peo = new PromptEntityOptions("\n请选择坡顶线(多段线/三维多段线):");
                peo.SetRejectMessage("必须选择多段线或三维多段线。\n");
                peo.AddAllowedClass(typeof(Polyline), true);
                peo.AddAllowedClass(typeof(Polyline3d), true);
                var perTop = ed.GetEntity(peo);
                if (perTop.Status != PromptStatus.OK) return;

                // 2. 选择坡底线
                peo.Message = "\n请选择坡底线(多段线/三维多段线): ";
                var perBottom = ed.GetEntity(peo);
                if (perBottom.Status != PromptStatus.OK) return;

                if (perTop.ObjectId == perBottom.ObjectId)
                {
                    ed.WriteMessage("\n坡顶线和坡底线不能是同一条线。\n");
                    return;
                }
               

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var curveTop = tr.GetObject(perTop.ObjectId, OpenMode.ForWrite) as Curve;
                    var curveBottom = tr.GetObject(perBottom.ObjectId, OpenMode.ForWrite) as Curve;

                    if (curveTop == null || curveBottom == null)
                    {
                        ed.WriteMessage("\n所选对象无效。\n");
                        return;
                    }
                    curveBottom.ColorIndex = 5; // 设置坡底线为红色
                    curveTop.ColorIndex = 5;
                    // 提取顶点
                    var ptsTop = SurveyUtils.ExtractVertices(curveTop, tr);
                    var ptsBottom = SurveyUtils.ExtractVertices(curveBottom, tr);

                    if (ptsTop.Count < 2 || ptsBottom.Count < 2)
                    {
                        ed.WriteMessage("\n折线顶点不足。\n");
                        return;
                    }

                    // 自动判断方向：确保起点相近
                    ptsBottom = AdjustDirection(ptsTop, ptsBottom);

                    var segLensTop = SurveyUtils.SegmentLengths(ptsTop);
                    var segLensBottom = SurveyUtils.SegmentLengths(ptsBottom);
                    double lenTop = segLensTop.Sum();
                    double lenBottom = segLensBottom.Sum();

                    if (lenTop <= 0 || lenBottom <= 0)
                    {
                        ed.WriteMessage("\n折线长度无效。\n");
                        return;
                    }

                    // ★★★ 核心优化：自适应采样 ★★★
                    var adaptiveFractions = GetAdaptiveFractions(ptsTop, segLensTop, groundSpacing);

                    SurveyUtils.EnsureLayer(db, tr, LayerName);

                    for (int i = 0; i < adaptiveFractions.Count; i++)
                    {
                        double frac = adaptiveFractions[i];
                        double dTop = frac * lenTop;
                        double dBottom = frac * lenBottom;

                        var ptTop = SurveyUtils.InterpolateAlong(ptsTop, segLensTop, dTop);
                        var ptBottom = SurveyUtils.InterpolateAlong(ptsBottom, segLensBottom, dBottom);

                        double dist = ptTop.DistanceTo(ptBottom);

                        if (i % 2 == 0)
                        {
                            // 长示坡线：从坡顶到坡底
                            AddLine(db, tr, ptTop, ptBottom);
                        }
                        else
                        {
                            // 短示坡线：从坡顶向下延伸 1/4 距离
                            var vec = (ptBottom - ptTop) * 0.25;  
                            if(vec.Length > 1) // 确保短线不会过长
                                vec = vec.GetNormal() * short_line;
                            var ptShort = ptTop + vec;
                            AddLine(db, tr, ptTop, ptShort);
                        }
                    }

                    tr.Commit();

                    ed.WriteMessage(
                        $"\n示坡线绘制完成，共 {adaptiveFractions.Count} 条线，实地间距: {groundSpacing:F2}m");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n发生错误: {ex.Message}");
            }
        }

        #region 自适应采样算法

        /// <summary>
        /// 获取自适应采样比例列表
        /// 基于空间距离动态调整采样密度，避免拐点处聚集
        /// </summary>
        /// <param name="points">曲线顶点列表</param>
        /// <param name="segLens">分段长度列表</param>
        /// <param name="targetSpacing">目标空间间距</param>
        /// <returns>0~1之间的比例列表</returns>
        private List<double> GetAdaptiveFractions(
            List<Point3d> points,
            List<double> segLens,
            double targetSpacing)
        {
            double totalLen = segLens.Sum();
            var fractions = new List<double> { 0.0 }; // 起点

            double currentDist = 0.0;
            Point3d lastSampled = points.First();

            while (currentDist < totalLen)
            {
                double nextDist = currentDist + targetSpacing;

                // 如果超出总长，添加终点并结束
                if (nextDist >= totalLen)
                {
                    // 确保终点与最后一个采样点有足够距离
                    if (fractions.Last() < 0.99)
                        fractions.Add(1.0);
                    break;
                }

                var candidate = SurveyUtils.InterpolateAlong(points, segLens, nextDist);
                double actualSpacing = candidate.DistanceTo(lastSampled);

                // 动态调整步长
                double adjustedDist = nextDist;
                if (actualSpacing < targetSpacing * 0.4)
                {
                    // 严重聚集（拐点处）：大幅增加步长
                    double factor = targetSpacing / Math.Max(actualSpacing, 0.001);
                    adjustedDist = currentDist + targetSpacing * Math.Min(factor, 3.0);
                    candidate = SurveyUtils.InterpolateAlong(points, segLens, adjustedDist);
                }
                else if (actualSpacing > targetSpacing * 1.8)
                {
                    // 过于稀疏（直线段）：适当回退
                    double factor = targetSpacing / actualSpacing;
                    adjustedDist = currentDist + targetSpacing * factor;
                    candidate = SurveyUtils.InterpolateAlong(points, segLens, adjustedDist);
                }

                // 再次验证调整后的间距
                double finalSpacing = candidate.DistanceTo(lastSampled);
                if (finalSpacing < targetSpacing * 0.3)
                {
                    // 调整后仍然太近，跳过此点
                    currentDist = adjustedDist + targetSpacing * 0.5;
                    continue;
                }

                double frac = adjustedDist / totalLen;
                // 避免重复添加相同或极近的比例
                if (frac - fractions.Last() > 0.001)
                {
                    fractions.Add(frac);
                    lastSampled = candidate;
                }

                currentDist = adjustedDist;
            }

            return fractions;
        }

        #endregion

        #region 辅助方法

        /// <summary>
        /// 自动调整第二条曲线的方向，使其起点靠近第一条曲线的起点
        /// </summary>
        private List<Point3d> AdjustDirection(List<Point3d> pts1, List<Point3d> pts2)
        {
            double distStartStart = pts1.First().DistanceTo(pts2.First());
            double distStartEnd = pts1.First().DistanceTo(pts2.Last());

            if (distStartStart > distStartEnd)
            {
                // 需要反转
                var reversed = new List<Point3d>(pts2);
                reversed.Reverse();
                return reversed;
            }

            return pts2;
        }

        /// <summary>
        /// 添加线段到模型空间
        /// </summary>
        private void AddLine(Database db, Transaction tr, Point3d start, Point3d end)
        {
            var ln = new Line(start, end);
            ln.Layer = LayerName;
            ln.ColorIndex = 5; // 蓝色
            SurveyUtils.AddEntityToModelSpace(db, tr, ln);
        }

        #endregion

    }
}