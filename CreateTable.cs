using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Colors;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoCadLineTableCreator
{
    public class LineTableCommands
    {
        // 存储表格信息用于后续文字添加
        private static TableInfo _lastTable;

        private class TableInfo
        {
            public Point3d TopLeft { get; set; }
            public int Rows { get; set; }
            public int Cols { get; set; }
            public List<double> ColumnWidths { get; set; }
            public double RowHeight { get; set; }
            public double TotalWidth { get; set; }
            public double TotalHeight { get; set; }

            public Point3d GetCellCenter(int row, int col)
            {
                double xOffset = ColumnWidths.Take(col).Sum();
                double cellWidth = ColumnWidths[col];
                double centerX = TopLeft.X + xOffset + cellWidth / 2;
                double centerY = TopLeft.Y - (row * RowHeight) - RowHeight / 2;
                return new Point3d(centerX, centerY, 0);
            }
        }

        /// <summary>
        /// 创建表格核心方法
        /// </summary>
        private TableInfo CreateTable(Database db, Point3d topLeft,
            int rows, int cols, List<double> columnWidths,
            double rowHeight, double totalHeight, double textHeight)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var ed = Application.DocumentManager.MdiActiveDocument.Editor;
                try
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord btr = (BlockTableRecord)tr.GetObject(
                        bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    // 颜色定义
                    Color lineColor = Color.FromRgb(255, 255, 255);
                    //Color bgColor = Color.FromRgb(255, 255, 255);

                    double totalWidth = columnWidths.Sum();

                    // 计算列X坐标
                    List<double> xPos = new List<double> { 0 };
                    double cumX = 0;
                    foreach (double w in columnWidths)
                    {
                        cumX += w;
                        xPos.Add(cumX);
                    }

                    // 计算行Y坐标
                    List<double> yPos = new List<double>();
                    for (int i = 0; i <= rows; i++)
                    {
                        yPos.Add(i * rowHeight);
                    }

                    // 绘制外边框（加粗）
                    DrawOuterBorder(btr, tr, topLeft, totalWidth, totalHeight, lineColor);

                    // 绘制内部横线
                    for (int i = 1; i < rows; i++)
                    {
                        double y = topLeft.Y - yPos[i];
                        AddLineToModelSpace(
                            new Point3d(topLeft.X, y, 0),
                            new Point3d(topLeft.X + totalWidth, y, 0),
                            lineColor, LineWeight.LineWeight018, btr, tr);
                    }

                    // 绘制内部竖线
                    for (int i = 1; i < cols; i++)
                    {
                        double x = topLeft.X + xPos[i];
                        AddLineToModelSpace(
                            new Point3d(x, topLeft.Y, 0),
                            new Point3d(x, topLeft.Y - totalHeight, 0),
                            lineColor, LineWeight.LineWeight018, btr, tr);
                    }

                    // 绘制背景填充
                    //DrawCellBackgrounds(btr, tr, topLeft, rows, cols, xPos, yPos, bgColor);

                    tr.Commit();

                    // 保存表格信息
                    var tableInfo = new TableInfo
                    {
                        TopLeft = topLeft,
                        Rows = rows,
                        Cols = cols,
                        ColumnWidths = columnWidths,
                        RowHeight = rowHeight,
                        TotalWidth = totalWidth,
                        TotalHeight = totalHeight
                    };

                    _lastTable = tableInfo;

                    PrintCellCenters(ed, tableInfo);

                    return tableInfo;
                }
                catch (System.Exception ex)
                {
                    ed.WriteMessage($"\n✗ 创建表格失败：{ex.Message}");
                    tr.Abort();
                    return null;
                }
            }
        }

        private void DrawOuterBorder(BlockTableRecord btr, Transaction tr,
            Point3d topLeft, double totalWidth, double totalHeight, Color color)
        {
            Point3d topRight = new Point3d(topLeft.X + totalWidth, topLeft.Y, 0);
            Point3d bottomLeft = new Point3d(topLeft.X, topLeft.Y - totalHeight, 0);
            Point3d bottomRight = new Point3d(topLeft.X + totalWidth, topLeft.Y - totalHeight, 0);

            AddLineToModelSpace(topLeft, topRight, color, LineWeight.LineWeight050, btr, tr);
            AddLineToModelSpace(topRight, bottomRight, color, LineWeight.LineWeight050, btr, tr);
            AddLineToModelSpace(bottomRight, bottomLeft, color, LineWeight.LineWeight050, btr, tr);
            AddLineToModelSpace(bottomLeft, topLeft, color, LineWeight.LineWeight050, btr, tr);
        }

        //private void DrawCellBackgrounds(BlockTableRecord btr, Transaction tr,
        //    Point3d topLeft, int rows, int cols, List<double> xPos, List<double> yPos, Color bgColor)
        //{
        //    for (int row = 0; row < rows; row++)
        //    {
        //        for (int col = 0; col < cols; col++)
        //        {
        //            double cellLeft = topLeft.X + xPos[col];
        //            double cellRight = topLeft.X + xPos[col + 1];
        //            double cellTop = topLeft.Y - yPos[row];
        //            double cellBottom = topLeft.Y - yPos[row + 1];

        //            using (Polyline cellBg = new Polyline())
        //            {
        //                cellBg.AddVertexAt(0, new Point2d(cellLeft, cellTop), 0, 0, 0);
        //                cellBg.AddVertexAt(1, new Point2d(cellRight, cellTop), 0, 0, 0);
        //                cellBg.AddVertexAt(2, new Point2d(cellRight, cellBottom), 0, 0, 0);
        //                cellBg.AddVertexAt(3, new Point2d(cellLeft, cellBottom), 0, 0, 0);
        //                cellBg.Closed = true;
        //                cellBg.Color = bgColor;
        //                cellBg.ConstantWidth = 0; // 背景不需要线宽

        //                btr.AppendEntity(cellBg);
        //                tr.AddNewlyCreatedDBObject(cellBg, true);
        //            }
        //        }
        //    }
        //}

        private void AddLineToModelSpace(Point3d start, Point3d end,
            Color color, LineWeight weight, BlockTableRecord btr, Transaction tr)
        {
            using (Line line = new Line(start, end))
            {
                line.Color = color;
                line.LineWeight = weight;
                btr.AppendEntity(line);
                tr.AddNewlyCreatedDBObject(line, true);
            }
        }

        private void PrintCellCenters(Editor ed, TableInfo table)
        {
            ed.WriteMessage("\n单元格中心点坐标：");
            for (int row = 0; row < table.Rows; row++)
            {
                for (int col = 0; col < table.Cols; col++)
                {
                    Point3d center = table.GetCellCenter(row, col);
                    ed.WriteMessage($"\n  行{row + 1}列{col + 1}: ({center.X:F2}, {center.Y:F2})");
                }
            }
        }

        [CommandMethod("QTABLE")]
        public void QuickTable()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;
            Editor ed = doc.Editor;

            try
            {
                // 获取行数
                var pioRows = new PromptIntegerOptions("\n行数: ")
                {
                    LowerLimit = 1,
                    UpperLimit = 50
                };
                var pirRows = ed.GetInteger(pioRows);
                if (pirRows.Status != PromptStatus.OK) return;
                int rows = pirRows.Value;

                // 获取列数
                var pioCols = new PromptIntegerOptions("\n列数: ")
                {
                    LowerLimit = 1,
                    UpperLimit = 50
                };
                var pirCols = ed.GetInteger(pioCols);
                if (pirCols.Status != PromptStatus.OK) return;
                int cols = pirCols.Value;

                // 选择区域
                var ppo1 = new PromptPointOptions("\n第一角点: ");
                var ppr1 = ed.GetPoint(ppo1);
                if (ppr1.Status != PromptStatus.OK) return;

                var pco = new PromptCornerOptions("\n对角点: ", ppr1.Value);
                var ppr2 = ed.GetCorner(pco);
                if (ppr2.Status != PromptStatus.OK) return;

                // 计算区域参数
                Point3d p1 = ppr1.Value;
                Point3d p2 = ppr2.Value;
                double minX = Math.Min(p1.X, p2.X);
                double maxX = Math.Max(p1.X, p2.X);
                double maxY = Math.Max(p1.Y, p2.Y);
                double minY = Math.Min(p1.Y, p2.Y);

                double totalWidth = maxX - minX;
                double totalHeight = maxY - minY;
                Point3d topLeft = new Point3d(minX, maxY, 0);

                // 等分列宽
                double colWidth = totalWidth / cols;
                List<double> columnWidths = new List<double>();
                for (int i = 0; i < cols; i++)
                    columnWidths.Add(colWidth);

                double rowHeight = totalHeight / rows;
                double textHeight = Math.Min(rowHeight, colWidth) * 0.4;

                var tableInfo = CreateTable(db, topLeft, rows, cols, columnWidths,
                    rowHeight, totalHeight, textHeight);

                if (tableInfo != null)
                {
                    ed.WriteMessage($"\n✓ 快速表格创建完成：{rows}行 x {cols}列");
                    ed.WriteMessage($"\n  总尺寸：{totalWidth:F1} x {totalHeight:F1}");
                    ed.WriteMessage($"\n  列宽：{colWidth:F1}，行高：{rowHeight:F1}");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n✗ 错误：{ex.Message}");
            }
        }

        [CommandMethod("ADDTEXT")]
        public void AddTextToCell()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;
            Editor ed = doc.Editor;

            try
            {
                if (_lastTable == null)
                {
                    ed.WriteMessage("\n请先使用QTABLE命令创建表格");
                    return;
                }

                PromptPointResult ppr = ed.GetPoint("\n指定文字位置（单元格中心）: ");
                if (ppr.Status != PromptStatus.OK) return;

                // 查找最近的单元格
                var (row, col) = FindNearestCell(ppr.Value);
                if (row == -1)
                {
                    ed.WriteMessage("\n选点不在表格范围内");
                    return;
                }

                Point3d cellCenter = _lastTable.GetCellCenter(row, col);

                PromptStringOptions pso = new PromptStringOptions($"\n输入文字内容 (行{row + 1},列{col + 1}): ")
                {
                    AllowSpaces = true
                };
                PromptResult pr = ed.GetString(pso);
                if (pr.Status != PromptStatus.OK) return;

                double textHeight = Math.Min(_lastTable.RowHeight,
                    _lastTable.ColumnWidths[col]) * 0.4;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord btr = (BlockTableRecord)tr.GetObject(
                        bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    using (DBText text = new DBText())
                    {
                        text.TextString = pr.StringResult;
                        text.Height = textHeight;
                        text.Color = Color.FromRgb(255, 255, 255);
                        text.HorizontalMode = TextHorizontalMode.TextCenter;
                        text.VerticalMode = TextVerticalMode.TextVerticalMid;
                        text.AlignmentPoint = cellCenter;
                        text.Position = cellCenter;

                        btr.AppendEntity(text);
                        tr.AddNewlyCreatedDBObject(text, true);
                    }

                    tr.Commit();
                    ed.WriteMessage($"\n✓ 文字已添加到行{row + 1}列{col + 1}");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n✗ 错误：{ex.Message}");
            }
        }

        private (int row, int col) FindNearestCell(Point3d point)
        {
            if (_lastTable == null) return (-1, -1);

            // 检查点是否在表格范围内
            if (point.X < _lastTable.TopLeft.X ||
                point.X > _lastTable.TopLeft.X + _lastTable.TotalWidth ||
                point.Y > _lastTable.TopLeft.Y ||
                point.Y < _lastTable.TopLeft.Y - _lastTable.TotalHeight)
            {
                return (-1, -1);
            }

            // 计算列索引
            double relativeX = point.X - _lastTable.TopLeft.X;
            int col = 0;
            double xAccum = 0;
            for (int i = 0; i < _lastTable.Cols; i++)
            {
                xAccum += _lastTable.ColumnWidths[i];
                if (relativeX <= xAccum)
                {
                    col = i;
                    break;
                }
            }

            // 计算行索引
            double relativeY = _lastTable.TopLeft.Y - point.Y;
            int row = (int)(relativeY / _lastTable.RowHeight);
            if (row >= _lastTable.Rows) row = _lastTable.Rows - 1;

            return (row, col);
        }
    }
}