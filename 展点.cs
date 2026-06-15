using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using System;
using System.Collections.Generic;
using System.IO;

using System.Windows.Forms;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace 测绘插件
{
    public class 展点
    {
        private const string GcdLayer = "GCD";
        private const string ZdhLayer = "ZDH";

        //展点导入
        [CommandMethod("ImportPoints")]
        public void ImportPoints()
        {
            Document doc = AcadApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Filter = "DAT数据文件 (*.dat)|*.dat|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*";
                    dlg.Title = "选择DAT数据文件";
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    string filePath = dlg.FileName;

                    var pdo = new PromptDoubleOptions("请输入注记字高 <0.25>: ") { DefaultValue = 0.25 };
                    var pdr = ed.GetDouble(pdo);
                    if (pdr.Status != PromptStatus.OK) return;
                    double textHeight = pdr.Value;

                    var lines = File.ReadAllLines(filePath, System.Text.Encoding.Default);
                    int count = 0;
                    int errors = 0;

                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        SurveyUtils.EnsureLayer(db, tr, ZdhLayer, 3);

                        var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                        var btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite) as BlockTableRecord;

                        foreach (string line in lines)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;

                            var parts = line.Split(',');
                            if (parts.Length < 4) continue;

                            try
                            {
                                string pno = parts[0].Trim();
                                double datY = double.Parse(parts[2]);
                                double datX = double.Parse(parts[3]);
                                double h = parts.Length >= 5 ? double.Parse(parts[4]) : 0;

                                double cadX = datY;
                                double cadY = datX;
                                var pt = new Point3d(cadX, cadY, h);

                                // 点位标记（DBPoint）
                                var dbPt = new DBPoint(pt);
                                dbPt.Layer = ZdhLayer;
                                dbPt.ColorIndex = 3;
                                btr.AppendEntity(dbPt);
                                tr.AddNewlyCreatedDBObject(dbPt, true);

                                // 点号（正右方，蓝色）
                                var txtNo = new DBText
                                {
                                    Position = new Point3d(cadX + textHeight * 0.3, cadY - textHeight * 0.5, h),
                                    Height = textHeight,
                                    TextString = pno,
                                    Layer = ZdhLayer,
                                    ColorIndex = 5,
                                    HorizontalMode = TextHorizontalMode.TextLeft,
                                    VerticalMode = TextVerticalMode.TextBase
                                };
                                btr.AppendEntity(txtNo);
                                tr.AddNewlyCreatedDBObject(txtNo, true);

                                // 高程（点号右侧，绿色）
                                var txtElev = new DBText
                                {
                                    Position = new Point3d(cadX + textHeight * (0.3 + pno.Length * 0.85), cadY - textHeight * 0.5, h),
                                    Height = textHeight,
                                    TextString = h.ToString("F3"),
                                    Layer = ZdhLayer,
                                    ColorIndex = 3,
                                    HorizontalMode = TextHorizontalMode.TextLeft,
                                    VerticalMode = TextVerticalMode.TextBase
                                };
                                btr.AppendEntity(txtElev);
                                tr.AddNewlyCreatedDBObject(txtElev, true);

                                count++;
                            }
                            catch
                            {
                                errors++;
                            }
                        }

                        tr.Commit();
                    }

                    ed.WriteMessage($"展点完成: 成功 {count} 个点（ZDH图层: 点号+高程），失败 {errors} 条记录\n");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }

        //导出高程点到DAT
        [CommandMethod("ExportPoints")]
        public void ExportPoints()
        {
            Document doc = AcadApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var pso = new PromptSelectionOptions { MessageForAdding = "\n请选择要导出的高程点(DBPoint点对象): " };
                var tv = new[] {
                    new TypedValue((int)DxfCode.Start, "POINT")
                };
                var sf = new SelectionFilter(tv);
                var psr = ed.GetSelection(pso, sf);
                if (psr.Status != PromptStatus.OK) return;

                var pio = new PromptIntegerOptions("请输入起始点号 <1>: ") { DefaultValue = 1 };
                var pir = ed.GetInteger(pio);
                if (pir.Status != PromptStatus.OK) return;
                int startNum = pir.Value;

                using (var dlg = new SaveFileDialog())
                {
                    dlg.Filter = "DAT数据文件 (*.dat)|*.dat|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*";
                    dlg.Title = "保存DAT数据文件";
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    string savePath = dlg.FileName;

                    var pts = new List<Point3d>();

                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (ObjectId id in psr.Value.GetObjectIds())
                        {
                            var dp = tr.GetObject(id, OpenMode.ForRead) as DBPoint;
                            if (dp != null)
                                pts.Add(dp.Position);
                        }
                        tr.Commit();
                    }

                    if (pts.Count == 0)
                    {
                        ed.WriteMessage("未找到有效的DBPoint高程点。\n");
                        return;
                    }

                    using (var sw = new StreamWriter(savePath, false, System.Text.Encoding.Default))
                    {
                        for (int i = 0; i < pts.Count; i++)
                        {
                            var p = pts[i];
                            double datY = p.X;  // CAD X → 大地Y（东）
                            double datX = p.Y;  // CAD Y → 大地X（北）
                            sw.WriteLine($"{startNum + i},,{datY:F3},{datX:F3},{p.Z:F3}");
                        }
                    }

                    ed.WriteMessage($"导出完成: {pts.Count} 个高程点 → {savePath}\n");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }



        private const string BlockName = "GCD_POINT";

        [CommandMethod("ZGCD")]
        public void ZGCD()
        {
            Document doc = AcadApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Filter = "DAT数据文件 (*.dat)|*.dat|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*";
                    dlg.Title = "选择DAT数据文件";
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    string filePath = dlg.FileName;

                    var pdo = new PromptDoubleOptions("请输入注记字高 <0.25>: ") { DefaultValue = 0.25 };
                    var pdr = ed.GetDouble(pdo);
                    if (pdr.Status != PromptStatus.OK) return;
                    double textHeight = pdr.Value;

                    var lines = File.ReadAllLines(filePath, System.Text.Encoding.Default);
                    int count = 0;
                    int errors = 0;

                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        SurveyUtils.EnsureLayer(db, tr, GcdLayer, 3);
                        SurveyUtils.EnsureLayer(db, tr, ZdhLayer, 5);

                        var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                        var btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite) as BlockTableRecord;

                        // 创建或获取高程点块定义
                        ObjectId blockDefId = GetOrCreateBlockDef(db, tr, textHeight);

                        foreach (string line in lines)
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;

                            var parts = line.Split(',');
                            if (parts.Length < 3) continue;

                            try
                            {
                                string pno = parts[0].Trim();

                                // 标准DAT格式：点号,编码,Y坐标,X坐标,高程
                                // 或：点号,,Y坐标,X坐标,高程
                                double datY, datX, h = 0;

                                if (parts.Length >= 4)
                                {
                                    datY = double.Parse(parts[2]);  // 测量Y坐标（对应CAD的X）
                                    datX = double.Parse(parts[3]);  // 测量X坐标（对应CAD的Y）
                                }
                                else
                                {
                                    continue;  // 数据不完整，跳过
                                }

                                if (parts.Length >= 5)
                                {
                                    h = double.Parse(parts[4]);
                                }

                                double cadX = datY;  // 测量Y → CAD X
                                double cadY = datX;  // 测量X → CAD Y
                                var pt = new Point3d(cadX, cadY, h);
                                // GCD图层：插入高程点块（内含点标记+高程文字）
                                var blockRef = new BlockReference(pt, blockDefId);


                                blockRef.Layer = GcdLayer;
                                btr.AppendEntity(blockRef);
                                tr.AddNewlyCreatedDBObject(blockRef, true);

                                //设置高程属性值
                                //foreach (ObjectId attId in blockRef.AttributeCollection)
                                //{
                                //    var att = tr.GetObject(attId, OpenMode.ForWrite) as AttributeReference;
                                //    if (att != null && att.Tag == "ELEV")
                                //    {
                                //        att.TextString = h.ToString("F3");
                                //        att.Visible = true;
                                //        att.Height = textHeight;
                                //    }
                                //}
                                //高程注记
                                double GHeight = textHeight;
                                var GptNoPos = new Point3d(cadX + textHeight * 0.5, cadY - textHeight * 0.5, h);
                                var txtG = new DBText
                                {
                                    Position = GptNoPos,
                                    Height = GHeight,
                                    TextString = h.ToString("F3"),
                                    Layer = GcdLayer,
                                    ColorIndex = 1,
                                    HorizontalMode = TextHorizontalMode.TextLeft,
                                    VerticalMode = TextVerticalMode.TextBase
                                };
                                btr.AppendEntity(txtG);
                                tr.AddNewlyCreatedDBObject(txtG, true);


                                // ZDH图层：点号
                                double noHeight = textHeight;
                                var ptNoPos = new Point3d(cadX + textHeight * 0.5, cadY + textHeight, h);
                                var txtNo = new DBText
                                {
                                    Position = ptNoPos,
                                    Height = noHeight,
                                    TextString = pno,
                                    Layer = ZdhLayer,
                                    ColorIndex = 5,
                                    HorizontalMode = TextHorizontalMode.TextLeft,
                                    VerticalMode = TextVerticalMode.TextBase
                                };
                                btr.AppendEntity(txtNo);
                                tr.AddNewlyCreatedDBObject(txtNo, true);

                                count++;
                            }
                            catch
                            {
                                errors++;
                            }
                        }

                        tr.Commit();
                    }

                    ed.WriteMessage($"展点完成: 成功 {count} 个点（GCD图层:高程点块, ZDH图层:点号），失败 {errors} 条记录\n");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("发生错误: " + ex.Message + "\n");
            }
        }

        private ObjectId GetOrCreateBlockDef(Database db, Transaction tr, double textHeight)
        {
            var bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;

            // 如果已存在该块定义则直接返回
            if (bt.Has(BlockName))
                return bt[BlockName];

            // 创建块定义
            var btrDef = new BlockTableRecord();
            btrDef.Name = BlockName;
            btrDef.Origin = Point3d.Origin;

            double r = textHeight * 0.2;
            double halfLen = textHeight * 0.3;

            // 圆
            var circle = new Circle(Point3d.Origin, Vector3d.ZAxis, r);
            circle.ColorIndex = 3;
            circle.LineWeight = LineWeight.LineWeight030;
            btrDef.AppendEntity(circle);

            // 十字交叉线
            var lineH = new Line(
                new Point3d(-halfLen, halfLen, 0),
                new Point3d(halfLen, -halfLen, 0));
            lineH.ColorIndex = 3;
            lineH.LineWeight = LineWeight.LineWeight030;
            btrDef.AppendEntity(lineH);

            var lineV = new Line(
                new Point3d(halfLen, halfLen, 0),
                new Point3d(-halfLen, -halfLen, 0));
            lineV.ColorIndex = 3;
            lineV.LineWeight = LineWeight.LineWeight030;
            btrDef.AppendEntity(lineV);

   

            //// 高程属性定义（放在点标记右侧下方）
            //var attDef = new AttributeDefinition();

            //attDef.Position = new Point3d(textHeight * 0.5, -textHeight * 2, 0);
            //attDef.TextString = "0.000";
            //attDef.Tag = "ELEV";
            //attDef.Prompt = "高程";
            //attDef.Height = textHeight * 0.8;
            //attDef.ColorIndex = 3;
            //attDef.Visible = true;
            //attDef.HorizontalMode = TextHorizontalMode.TextLeft;
            //attDef.VerticalMode = TextVerticalMode.TextBase;
            //btrDef.AppendEntity(attDef);

            bt.UpgradeOpen();
            ObjectId btrId = bt.Add(btrDef);
            tr.AddNewlyCreatedDBObject(btrDef, true);

            return btrId;
        }



    }
}
