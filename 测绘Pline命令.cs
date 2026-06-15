using System;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.EditorInput;
using System.Collections.Generic;

namespace 测绘插件
{
    enum XmapLineStatus
    {
        None,
        Cancel,
        Error,
        Close,
        OK,
        Line,
        Arc
    }
    /// <summary>
    /// 绘制测量用多段线，命令：XmapPline
    /// </summary>
    public class XmapLineClass : DrawJig
    {
        Polyline 拖线对象;
        Polyline 鼠标拖线;
        Circle 圆拖线1;
        Circle 圆拖线2;
        Xline 射线1;
        Xline 射线2;
        Point2d 两圆交点1, 两圆交点2;
        DynamicDimensionDataCollection 动态尺寸数据集合;
        AlignedDimension 长度尺寸;
        Point3AngularDimension 角度尺寸;
        int 尺寸_Index;
        double 尺寸_Value;

        public XmapLineClass()
        {
            拖线对象 = new Polyline();
            拖线对象.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
            拖线对象.AddVertexAt(1, new Point2d(0, 0), 0, 0, 0);
            拖线对象.SetDatabaseDefaults();
            鼠标拖线 = new Polyline();
            鼠标拖线.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);
            鼠标拖线.AddVertexAt(1, new Point2d(0, 0), 0, 0, 0);
            鼠标拖线.SetDatabaseDefaults();

            圆拖线1 = new Circle();
            圆拖线1.SetDatabaseDefaults();
            圆拖线2 = new Circle();
            圆拖线2.SetDatabaseDefaults();

            射线1 = new Xline();
            射线1.SetDatabaseDefaults();
            射线2 = new Xline();
            射线2.SetDatabaseDefaults();

            圆弧逆时针 = true;
            显示鼠标拖线 = false;

            动态尺寸数据集合 = new DynamicDimensionDataCollection();
            //长度
            长度尺寸 = new AlignedDimension();
            长度尺寸.SetDatabaseDefaults();
            长度尺寸.Oblique = 0;
            长度尺寸.DynamicDimension = true;
            动态尺寸数据集合.Add(new DynamicDimensionData(长度尺寸, false, true));//目前没办法对尺寸启用编辑功能 ，所以关闭可编辑属性
            //角度
            角度尺寸 = new Point3AngularDimension();
            角度尺寸.SetDatabaseDefaults();
            角度尺寸.DynamicDimension = true;
            动态尺寸数据集合.Add(new DynamicDimensionData(角度尺寸, false, true)); //目前没办法对尺寸启用编辑功能 ，所以关闭可编辑属性

            pPointOptions = new JigPromptPointOptions("");
            pAngleOptions = new JigPromptAngleOptions("");
            pDistanceOptions = new JigPromptDistanceOptions("");
            pStringOptions = new JigPromptStringOptions("");

            ed = Application.DocumentManager.MdiActiveDocument.Editor;
        }
        void 拖线_SetFirstPoint(Point2d p)
        {
            拖线对象.SetPointAt(0, p);
            鼠标拖线.SetPointAt(0, p);
            长度尺寸.XLine1Point = 鼠标拖线.GetPoint3dAt(0);
        }
        void 拖线_SetEndPoint(Point2d p)
        {
            拖线对象.SetPointAt(1, p);
        }
        void 拖线_SetBurgle(double Burgle)
        {
            拖线对象.SetBulgeAt(0, Burgle);
        }
        void 拖线_reset()
        {
            拖线对象.SetPointAt(1, 拖线对象.GetPoint2dAt(0));
            拖线对象.SetBulgeAt(0, 0);
            长度尺寸.XLine1Point = 长度尺寸.XLine2Point;
            角度尺寸.XLine1Point = 角度尺寸.XLine2Point;
        }
        double startWidth, endWidth;
        ObjectId pLineId;
        bool 起点;
        JigPromptPointOptions pPointOptions;
        JigPromptAngleOptions pAngleOptions;
        JigPromptDistanceOptions pDistanceOptions;
        JigPromptStringOptions pStringOptions;
        JigInputType pJigInputType;
        动态模式 p动态模式;
        Editor ed;
        Point2d 圆弧起点;
        Point2d 圆心;
        double 圆弧切线方向;
        Point2d 圆弧中点;
        double 圆弧包含角;
        double 圆弧弦长;
        double 圆弧半径;
        bool 圆弧逆时针;
        Point3d 当前鼠标位置;
        PromptPointResult res;
        double 输入角度;
        double 输入距离;
        string 输入字符串;
        bool 显示鼠标拖线;
        bool 显示圆1拖线;
        bool 显示圆2拖线;
        int 当前圆;
        bool 显示射线1拖线;
        bool 显示射线2拖线;
        int 当前射线;
        [CommandMethod("XmapPline")]
        public void Xpline()
        {
            ed.PointMonitor += ed_PointMonitor;
            startWidth = (double)Application.GetSystemVariable("PLINEWID");
            endWidth = startWidth;
            pJigInputType = JigInputType.点;
            pLineId = CreateEntity();
            起点 = false;
            XmapLineStatus pStatus = XmapLineStatus.OK;
            //进入绘直线模式
            do
            {
                pJigInputType = JigInputType.点;
                显示鼠标拖线 = false;
                显示圆1拖线 = false;
                显示圆2拖线 = false;
                当前圆 = -1;
                显示射线1拖线 = false;
                显示射线2拖线 = false;
                当前射线 = -1;
                pPointOptions.UserInputControls = UserInputControls.NullResponseAccepted;
                pPointOptions.UseBasePoint = false;
                if (起点 == false)
                {
                    拖线_reset();
                }
                else
                {
                    拖线_SetFirstPoint(GetPoint2dLast());
                    拖线_SetBurgle(0);
                }
                p动态模式 = 动态模式.直线;
                pPointOptions.Message = "\n输入下一个点或";
                if (起点 == false)
                {
                    p动态模式 = 动态模式.无;
                    pPointOptions.Keywords.Clear();
                    pPointOptions.Message = "\n输入起点";
                }
                else if (NumberOfVertices == 1)
                {
                    pPointOptions.Keywords.Clear();
                    pPointOptions.Keywords.Add("U", "U", "放弃(U)");
                    pPointOptions.Keywords.Add("A", "A", "圆弧(A)");
                    pPointOptions.Keywords.Add("H", "H", "半宽(H)");
                    pPointOptions.Keywords.Add("L", "L", "长度(L)");
                    pPointOptions.Keywords.Add("W", "W", "宽度(W)");
                    pPointOptions.Keywords.Add("T", "T", "垂线(T)");
                    pPointOptions.Keywords.Add("X", "X", "边长交会(X)");
                    pPointOptions.Keywords.Add("F", "F", "方向交会(F)");
                }
                else if (NumberOfVertices > 1)
                {
                    pPointOptions.Keywords.Clear();
                    pPointOptions.Keywords.Add("A", "A", "圆弧(A)");
                    pPointOptions.Keywords.Add("H", "H", "半宽(H)");
                    pPointOptions.Keywords.Add("L", "L", "长度(L)");
                    pPointOptions.Keywords.Add("U", "U", "放弃(U)");
                    pPointOptions.Keywords.Add("W", "W", "宽度(W)");
                    pPointOptions.Keywords.Add("C", "C", "闭合(C)");
                    pPointOptions.Keywords.Add("T", "T", "垂线(T)");
                    pPointOptions.Keywords.Add("G", "G", "隔一垂点(G)");
                    pPointOptions.Keywords.Add("X", "X", "边长交会(X)");
                    pPointOptions.Keywords.Add("F", "F", "方向交会(F)");
                    pPointOptions.Keywords.Add("B", "B", "垂线闭合(B)");
                    pPointOptions.Keywords.Add("Q", "Q", "前段反向(Q)");
                    pPointOptions.Keywords.Add("Z", "Z", "倒转(Z)");
                }
                res = ed.Drag(this) as PromptPointResult;
                if (res.Status == PromptStatus.Keyword)
                {
                    if (res.StringResult == "C")  // 闭合
                    {
                        pStatus = XmapLineStatus.Close;
                        break;
                    }
                    else if (res.StringResult == "U") //放弃
                    {
                        bool IsLineMode;
                        PressesU(out IsLineMode);
                        if (IsLineMode == false)
                        {
                            pStatus = PressesArc(); //进入圆弧模式
                        }
                    }
                    else if (res.StringResult == "H") // 半宽
                    {
                        if (PressesH() == false) break;
                    }
                    else if (res.StringResult == "T") // 垂线(T)
                    {
                        if (PressesT() == false) break;
                    }
                    else if (res.StringResult == "B") // 垂线闭合(B)
                    {
                        PressesB();
                        pStatus = XmapLineStatus.Close;
                        break;
                    }
                    else if (res.StringResult == "G") // 隔一垂点(G)
                    {
                        if (PressesG() == false) break;
                    }
                    else if (res.StringResult == "X") // 边长交会(X)
                    {
                        if (PressesX() == false) break;
                    }
                    else if (res.StringResult == "F") // 方向交会(F)
                    {
                        if (PressesF() == false) break;
                    }
                    else if (res.StringResult == "W") // 宽度(W)
                    {
                        if (PressesW() == false) break;
                    }
                    else if (res.StringResult == "Z") // 倒转(Z)
                    {
                        Reverse();
                        pStatus = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "L") // 长度
                    {
                        圆弧切线方向 = GetLastPointAndDir(out 圆弧起点);
                        p动态模式 = 动态模式.方向直线;
                        SetBulgeLast(0);
                        拖线_SetBurgle(0);
                        double L = 0;
                        if (JigGetDirLength("指定直线的长度", out L) == false)
                        {
                            break;
                        }
                        if (圆弧逆时针 == false) L = -L;
                        AddLineLast(L, startWidth, endWidth);
                    }
                    else if (res.StringResult == "A") // 圆弧
                    {
                        pStatus = PressesArc();
                    }
                    else if (res.StringResult == "Q") //前段反向(Q)
                    {
                        double b = GetBulgeLast(-1);
                        if (b == 0)
                        {
                            ed.WriteMessage("\n非圆弧段！");
                        }
                        else
                        {
                            SetBulgeLast(-b, -1);

                        }
                        pStatus = XmapLineStatus.OK;
                    }

                }
                else if (res.Status == PromptStatus.OK)
                {
                    Point2d p = new Point2d(res.Value.X, res.Value.Y);
                    if (起点 == false && NumberOfVertices == 1) //不能取消第一个点的原因
                    {
                        SetPointLast(p, 0, startWidth, endWidth);
                    }
                    else
                    {
                        AddVertexLast(p, 0, startWidth, endWidth);
                    }
                    起点 = true;
                }
                else if (res.Status == PromptStatus.None || res.Status == PromptStatus.Other)
                {
                    break;
                }
                else if (res.Status == PromptStatus.Cancel || res.Status == PromptStatus.Error)
                {
                    break;
                }
            } while (pStatus >= XmapLineStatus.OK);

            if (pStatus == XmapLineStatus.Close)
            {
                SetClosed();
            }
            else if (NumberOfVertices < 2)
            {
                EraseEntity();
            }
            ed.PointMonitor -= ed_PointMonitor;
        }
        //修改动态图形
        void ed_PointMonitor(object sender, PointMonitorEventArgs e)
        {
            鼠标拖线.SetPointAt(1, new Point2d(e.Context.RawPoint.X, e.Context.RawPoint.Y));
            if (起点)
            {
                长度尺寸.XLine2Point = e.Context.RawPoint;
                double s = GetCurrentViewHeight() * 0.075;
                double ang = Math.Atan2(长度尺寸.XLine2Point.Y - 长度尺寸.XLine1Point.Y, 长度尺寸.XLine2Point.X - 长度尺寸.XLine1Point.X);
                double ang2 = ang + Math.PI / 2;
                if (ang < 0) ang2 = ang - Math.PI / 2;
                double mx = 长度尺寸.XLine1Point.X + s * Math.Cos(ang2);
                double my = 长度尺寸.XLine1Point.Y + s * Math.Sin(ang2);
                长度尺寸.DimLinePoint = new Point3d(mx, my, 0);
                角度尺寸.CenterPoint = 长度尺寸.XLine1Point;
                角度尺寸.ArcPoint = e.Context.RawPoint;
                if (ang >= 0)
                {
                    角度尺寸.XLine1Point = new Point3d(角度尺寸.CenterPoint.X + s, 角度尺寸.CenterPoint.Y, 0);
                    角度尺寸.XLine2Point = e.Context.RawPoint;
                }
                else
                {
                    角度尺寸.XLine1Point = e.Context.RawPoint;
                    角度尺寸.XLine2Point = new Point3d(角度尺寸.CenterPoint.X + s, 角度尺寸.CenterPoint.Y, 0);
                }
            }
            if (当前圆 == 0)  //动态第一个圆
            {
                double s = 圆拖线1.Center.DistanceTo(e.Context.RawPoint);
                if (s > 0)
                {
                    圆拖线1.Radius = s;
                }
            }
            else if (当前圆 == 1)  //动态第二个圆
            {
                double s = 圆拖线2.Center.DistanceTo(e.Context.RawPoint);
                if (s > 0)
                {
                    圆拖线2.Radius = s;
                }
            }
            if (当前射线 == 0)  //动态第一射线
            {
                double s = 射线1.BasePoint.DistanceTo(e.Context.RawPoint);
                if (s > 0)
                {
                    射线1.SecondPoint = e.Context.RawPoint;
                }
            }
            else if (当前射线 == 1)  //动态第二个圆
            {
                double s = 射线2.BasePoint.DistanceTo(e.Context.RawPoint);
                if (s > 0)
                {
                    射线2.SecondPoint = e.Context.RawPoint;
                }
            }
        }

        bool PressesH()
        {
            if (GetDistance("指定起点半宽", startWidth / 2, out startWidth) == false)
            {
                return false;
            }
            else
            {
                startWidth *= 2;
            }
            if (GetDistance("指定端点半宽", startWidth / 2, out endWidth) == false)
            {
                return false;
            }
            else
            {
                endWidth *= 2;
            }
            //修改最好一点的宽度
            SetWidthLast(startWidth, endWidth);
            startWidth = endWidth;
            Application.SetSystemVariable("PLINEWID", endWidth);
            return true;
        }
        bool PressesW()
        {
            if (GetDistance("指定起点宽度", startWidth, out startWidth) == false)
            {
                return false;
            }
            if (GetDistance("指定端点宽度", startWidth, out endWidth) == false)
            {
                return false;
            }
            //修改最好一点的宽度
            SetWidthLast(startWidth, endWidth);
            startWidth = endWidth;
            Application.SetSystemVariable("PLINEWID", endWidth);
            return true;
        }
        void PressesU(out bool IsLineMode)
        {
            IsLineMode = true;
            if (NumberOfVertices > 1)
            {
                RemoveVertexLast();
                if (NumberOfVertices == 1)
                {
                    SetBulgeLast(0);
                }
                else
                {
                    double Bulge = GetBulgeLast(-1);
                    if (Bulge != 0)
                        IsLineMode = false;
                }
            }
            else
            {
                起点 = false;
                长度尺寸.XLine2Point = 长度尺寸.XLine1Point;
            }
            SetBulgeLast(0);
            拖线_SetFirstPoint(GetPoint2dLast());
            拖线_SetBurgle(0);
        }
        bool PressesT() //垂线
        {
            p动态模式 = 动态模式.方向直线;
            pDistanceOptions.Keywords.Clear();
            pDistanceOptions.Message = "\n指定直线的长度";
            pDistanceOptions.UseBasePoint = true;
            pJigInputType = JigInputType.距离;
            pDistanceOptions.UserInputControls = 0;
            pDistanceOptions.UserInputControls |= UserInputControls.NullResponseAccepted;
            pDistanceOptions.Keywords.Add("F", "F", "反向(F)");
            圆弧逆时针 = true;

            PromptDoubleResult res;
            SetBulgeLast(0); //清除原有设置
            拖线_SetBurgle(0);//清除原有设置
            do
            {
                圆弧切线方向 = GetLastPointAndDir(out 圆弧起点) + Math.PI * 0.5; //默认为左边
                pDistanceOptions.BasePoint = new Point3d(圆弧起点.X, 圆弧起点.Y, 0);

            going: res = ed.Drag(this) as PromptDoubleResult;
                if (res.Status == PromptStatus.Keyword)
                {
                    圆弧逆时针 = !圆弧逆时针;
                    goto going;
                }
                else if (res.Status == PromptStatus.OK)
                {
                    double L = res.Value;
                    if (圆弧逆时针 == false) L = -L;
                    AddLineLast(L, startWidth, endWidth);
                }
            } while (res.Status == PromptStatus.OK);
            if (res.Status == PromptStatus.Cancel)
                return false;
            else
                return true;
        }
        void PressesB() //垂线闭合
        {
            SetBulgeLast(0); //清除原有设置
            Point2d p1;
            double ang2 = GetLastPointAndDir(out p1);
            double ang1 = ang2 + Math.PI / 2;
            Point2d C = GetPoint2dFirst();  // 起点
            double Ax = p1.X, Ay = p1.Y;
            double Cx = C.X;
            double Cy = C.Y;
            double s = C.GetDistanceTo(p1); ;
            double Bx = Ax + s * Math.Cos(ang1);
            double By = Ay + s * Math.Sin(ang1);
            double Dx = Cx + s * Math.Cos(ang2);
            double Dy = Cy + s * Math.Sin(ang2);
            //求垂点
            double temp = (Bx - Ax) * (Dy - Cy) - (By - Ay) * (Dx - Cx);
            if (Math.Abs(temp) > 1.0e-10) //能做垂线
            {
                double R = ((Ay - Cy) * (Dx - Cx) - (Ax - Cx) * (Dy - Cy)) / temp;
                double x = Ax + R * (Bx - Ax); // 垂点
                double y = Ay + R * (By - Ay);//垂点
                AddVertexLast(new Point2d(x, y), 0, startWidth, endWidth);
            }
            else
            {
                ed.WriteMessage("三点一线，没有垂点！");
            }
        }
        bool 计算垂点(Point2d C, out Point2d 垂点)
        {
            Point2d p1 = 圆弧起点;
            垂点 = 圆弧起点;
            double ang2 = 圆弧切线方向;
            double ang1 = ang2 + Math.PI / 2;
            double Ax = p1.X, Ay = p1.Y;
            double Cx = C.X;
            double Cy = C.Y;
            double s = C.GetDistanceTo(p1); ;
            double Bx = Ax + s * Math.Cos(ang1);
            double By = Ay + s * Math.Sin(ang1);
            double Dx = Cx + s * Math.Cos(ang2);
            double Dy = Cy + s * Math.Sin(ang2);
            //求垂点
            double temp = (Bx - Ax) * (Dy - Cy) - (By - Ay) * (Dx - Cx);
            if (Math.Abs(temp) > 1.0e-10) //能做垂线
            {
                double R = ((Ay - Cy) * (Dx - Cx) - (Ax - Cx) * (Dy - Cy)) / temp;
                double x = Ax + R * (Bx - Ax); // 垂点
                double y = Ay + R * (By - Ay);//垂点
                垂点 = new Point2d(x, y);
                return true;
            }
            else
            {
                return false;
            }
        }
        bool PressesG() //隔一垂点
        {
            圆弧切线方向 = GetLastPointAndDir(out 圆弧起点);
            拖线对象.AddVertexAt(2, 圆弧起点, 0, startWidth, endWidth); // 添加一个点
            p动态模式 = 动态模式.隔一垂点;
            拖线_SetFirstPoint(圆弧起点);
            拖线_SetBurgle(0);
            SetBulgeLast(0); //清除原有设置
            Point2d C;
            bool rt = JigGetPointFromEditor("输入下一点", out C, true);
            拖线对象.RemoveVertexAt(2); // 删除添加点
            if (rt)
            {
                Point2d p;
                if (计算垂点(C, out p)) //能做垂线
                {
                    AddVertexLast(p, 0, startWidth, endWidth);
                }
                else
                {
                    ed.WriteMessage("三点一线，没有垂点！");
                }
                AddVertexLast(C, 0, startWidth, endWidth);
                return true;
            }
            else
            {
                return false;
            }
        }
        bool PressesX() //边长交会
        {
            显示鼠标拖线 = true;
            bool rt = false;
            Point2d p1 = new Point2d();
            if (JigGetPointFromEditor("输入第一点", out p1))
            {
                拖线_SetFirstPoint(p1);
                Point3d p = new Point3d(p1.X, p1.Y, 0);
                圆拖线1.Center = p;
                圆拖线1.Radius = 0.1;
                double s1;
                显示圆1拖线 = true;
                当前圆 = 0;
                if (JigGetLength("输入从第一点的边长", p, out s1, true))
                {
                    当前圆 = -1;
                    圆拖线1.Radius = s1;
                    if (JigGetPointFromEditor("输入第二点", out p1))
                    {
                        拖线_SetFirstPoint(p1);
                        p = new Point3d(p1.X, p1.Y, 0);
                        圆拖线2.Center = p;
                        圆拖线2.Radius = 0.1;
                        显示圆2拖线 = true;
                        当前圆 = 1;
                        if (JigGetLength("输入从第二点的边长", p, out s1, true))
                        {
                            int no = 确定两圆交点();
                            if (no == 2) //两个交点
                            {
                                当前圆 = -1;
                                圆拖线2.Radius = s1;
                                拖线_SetFirstPoint(GetPoint2dLast());
                                p动态模式 = 动态模式.两圆交点;
                                if (JigGetPointFromEditor("选择一个交点", out p1, true))
                                {
                                    确定两圆中的指定交点(p1, out p1);
                                    AddVertexLast(p1, 0, startWidth, endWidth);
                                    return true;
                                }
                            }
                            else if (no == 1) //一个交点
                            {
                                AddVertexLast(两圆交点1, 0, startWidth, endWidth);
                                return true;
                            }
                            else
                            {
                                ed.WriteMessage("没有交会点!");
                            }
                        }
                    }
                }
                显示圆1拖线 = false;
                显示圆2拖线 = false;
            }
            显示鼠标拖线 = false;
            return rt;
        }
        bool PressesF() // 方向交会
        {
            显示鼠标拖线 = true;
            bool rt = false;
            Point2d p1 = new Point2d();
            if (JigGetPointFromEditor("输入第一方向的第一点", out p1, true))
            {
                拖线_SetFirstPoint(p1);
                Point3d p = new Point3d(p1.X, p1.Y, 0);
                射线1.BasePoint = p;
                显示射线1拖线 = true;
                当前射线 = 0;
                if (JigGetPointFromEditor("输入第一方向的第二点", out p1, true))
                {
                    当前射线 = -1;
                    p = new Point3d(p1.X, p1.Y, 0);
                    射线1.SecondPoint = p;
                    if (JigGetPointFromEditor("输入第二方向的第一点", out p1, true))
                    {
                        拖线_SetFirstPoint(p1);
                        p = new Point3d(p1.X, p1.Y, 0);
                        射线2.BasePoint = p;
                        显示射线2拖线 = true;
                        当前射线 = 1;
                        if (JigGetPointFromEditor("输入第二方向的第二点", out p1, true))
                        {
                            当前射线 = -1;
                            p = new Point3d(p1.X, p1.Y, 0);
                            射线2.SecondPoint = p;
                            if (确定两射线交点(out p1))
                            {
                                AddVertexLast(p1, 0, startWidth, endWidth);
                                return true;
                            }
                            else
                            {
                                ed.WriteMessage("没有交会点!");
                            }
                        }
                    }
                }
                显示射线1拖线 = false;
                显示射线2拖线 = false;
                当前射线 = -1;
            }
            显示鼠标拖线 = false;
            return rt;
        }
        ObjectId CreateEntity()
        {
            Database db = Application.DocumentManager.MdiActiveDocument.Database; 
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                Polyline p = new Polyline();
                ObjectId id = btr.AppendEntity(p);
                tr.AddNewlyCreatedDBObject(p, true);
                tr.Commit();
                return id;
            }
        }
        void EraseEntity()
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.Erase();
                tr.Commit();
            }
        }
        void Reverse()
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.ReverseCurve();
                tr.Commit();
            }
        }
        void SetClosed()
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.Closed = true;
                tr.Commit();
            }
        }
        Point3d GetPoint3dLast(int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForRead);
                Point3d p = bt.GetPoint3dAt(bt.NumberOfVertices - 1 + index);
                tr.Commit();
                return p;
            }
        }
        int NumberOfVertices
        {
            get
            {
                Database db = HostApplicationServices.WorkingDatabase;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForRead);
                    int p = bt.NumberOfVertices;
                    tr.Commit();
                    return p;
                }
            }
        }
        Point2d GetPoint2dLast(int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForRead);
                Point2d p = bt.GetPoint2dAt(bt.NumberOfVertices - 1 + index);
                tr.Commit();
                return p;
            }
        }
        Point2d GetPoint2dFirst(int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForRead);
                Point2d p = bt.GetPoint2dAt(index);
                tr.Commit();
                return p;
            }
        }
        void AddVertexLast(Point2d p, double bulge, double startWidth, double endWidth, int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.AddVertexAt(bt.NumberOfVertices + index, p, bulge, startWidth, endWidth);
                tr.Commit();
            }
        }
        void SetPointLast(Point2d p, double bulge, double startWidth, double endWidth, int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.SetPointAt(bt.NumberOfVertices - 1 + index, p);
                bt.SetStartWidthAt(bt.NumberOfVertices - 1 + index, startWidth);
                bt.SetEndWidthAt(bt.NumberOfVertices - 1 + index, endWidth);
                bt.SetBulgeAt(bt.NumberOfVertices - 1 + index, bulge);
                tr.Commit();
            }
        }
        void SetWidthLast(double startWidth, double endWidth, int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.SetStartWidthAt(bt.NumberOfVertices - 1 + index, startWidth);
                bt.SetEndWidthAt(bt.NumberOfVertices - 1 + index, endWidth);
                tr.Commit();
            }
        }
        void SetBulgeLast(double bulge, int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                bt.SetBulgeAt(bt.NumberOfVertices - 1 + index, bulge);
                tr.Commit();
            }
        }
        double GetBulgeLast(int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForRead);
                double bulge = bt.GetBulgeAt(bt.NumberOfVertices - 1 + index);
                tr.Commit();
                return bulge;
            }
        }
        double GetLastPointAndDir(out Point2d pt)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForRead);
                pt = bt.GetPoint2dAt(bt.NumberOfVertices - 1);
                double dir = 0;
                if (bt.NumberOfVertices > 1)
                {
                    double bulge = bt.GetBulgeAt(bt.NumberOfVertices - 2);
                    Point2d p1 = bt.GetPoint2dAt(bt.NumberOfVertices - 2);
                    if (bulge == 0)  // 前面是直线
                    {
                        dir = Math.Atan2(pt.Y - p1.Y, pt.X - p1.X);
                    }
                    else //前面是圆弧
                    {
                        Point2d 圆心;
                        double r, startAngle, endAngle;
                        从曲度到圆弧(p1, pt, bulge, out 圆心, out r, out startAngle, out endAngle);
                        if (bulge < 0) // 顺时针方向
                        {
                            dir = endAngle - Math.PI / 2;
                        }
                        else
                        {
                            dir = endAngle + Math.PI / 2;

                        }
                    }
                    if (dir < 0) dir += Math.PI * 2;
                    else if (dir > Math.PI * 2) dir -= Math.PI * 2;
                }
                tr.Commit();
                拖线_SetFirstPoint(pt);
                return dir;
            }
        }
        static void 从曲度到圆弧(Point2d V1, Point2d V2, double burgle, out Point2d 圆心, out double r, out double startAngle, out double endAngle)
        {
            double s = V2.GetDistanceTo(V1) * 0.5;
            r = Math.Abs((burgle * burgle + 1) * 0.5 / burgle * s);
            double d = Math.Abs(burgle * s);
            double angle = Math.Atan2(V2.Y - V1.Y, V2.X - V1.X);
            if (burgle > 0.0f)
            {
                angle += Math.PI * 0.5;
            }
            else
            {
                angle -= Math.PI * 0.5;
            }
            //计算中点坐标
            double Mx = (V2.X + V1.X) * 0.5;
            double My = (V2.Y + V1.Y) * 0.5;

            //计算圆心
            double circleX = Mx + (r - d) * Math.Cos(angle);
            double circleY = My + (r - d) * Math.Sin(angle);
            //计算角度
            startAngle = Math.Atan2(V1.Y - circleY, V1.X - circleX);
            endAngle = Math.Atan2(V2.Y - circleY, V2.X - circleX);
            圆心 = new Point2d(circleX, circleY);
        }
        void RemoveVertexLast(int index = 0)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                if (bt.NumberOfVertices > 1 && bt.NumberOfVertices - 1 + index >= 0)
                {
                    bt.RemoveVertexAt(bt.NumberOfVertices - 1 + index); // 不能移除鼠标移动需要的顶点
                }
                tr.Commit();
            }
        }
        bool JigGetLength(string str, Point3d basept, out double d, bool AllowNone = false, bool AllowNegative = false, bool AllowZero = false)
        {
            d = 0;
            pDistanceOptions.Keywords.Clear();
            pDistanceOptions.Message = str;
            pDistanceOptions.BasePoint = basept;
            pDistanceOptions.UseBasePoint = true;
            pJigInputType = JigInputType.距离;
            pDistanceOptions.UserInputControls = 0;
            if (AllowNone) pDistanceOptions.UserInputControls |= UserInputControls.NullResponseAccepted;
            if (AllowNegative == false) pDistanceOptions.UserInputControls |= UserInputControls.NoNegativeResponseAccepted;
            if (AllowZero == false) pDistanceOptions.UserInputControls |= UserInputControls.NoZeroResponseAccepted;

            PromptDoubleResult res = ed.Drag(this) as PromptDoubleResult;
            if (res.Status == PromptStatus.OK)
            {
                d = res.Value;
                return true;
            }
            return false;
        }

        bool JigGetLength(string str, out double d, bool AllowNone = false, bool AllowNegative = false, bool AllowZero = false)
        {
            Point2d p = GetPoint2dLast();
            Point3d basept = new Point3d(p.X, p.Y, 0);
            d = 0;
            pDistanceOptions.Keywords.Clear();
            pDistanceOptions.Message = str;
            pDistanceOptions.BasePoint = basept;
            pDistanceOptions.UseBasePoint = true;
            pJigInputType = JigInputType.距离;
            pDistanceOptions.UserInputControls = 0;
            if (AllowNone) pDistanceOptions.UserInputControls |= UserInputControls.NullResponseAccepted;
            if (AllowNegative == false) pDistanceOptions.UserInputControls |= UserInputControls.NoNegativeResponseAccepted;
            if (AllowZero == false) pDistanceOptions.UserInputControls |= UserInputControls.NoZeroResponseAccepted;

            PromptDoubleResult res = ed.Drag(this) as PromptDoubleResult;
            if (res.Status == PromptStatus.OK)
            {
                d = res.Value;
                return true;
            }
            return false;
        }
        bool JigGetDirLength(string str, out double d, bool AllowNone = false, bool AllowNegative = false, bool AllowZero = false)
        {
            Point2d p = GetPoint2dLast();
            Point3d basept = new Point3d(p.X, p.Y, 0);
            d = 0;
            pDistanceOptions.Keywords.Clear();
            pDistanceOptions.Message = str;
            pDistanceOptions.BasePoint = basept;
            pDistanceOptions.UseBasePoint = true;
            pDistanceOptions.Keywords.Add("F", "F", "反向(F)");
            圆弧逆时针 = true;
            pJigInputType = JigInputType.距离;
            pDistanceOptions.UserInputControls = 0;
            if (AllowNone) pDistanceOptions.UserInputControls |= UserInputControls.NullResponseAccepted;
            if (AllowNegative == false) pDistanceOptions.UserInputControls |= UserInputControls.NoNegativeResponseAccepted;
            if (AllowZero == false) pDistanceOptions.UserInputControls |= UserInputControls.NoZeroResponseAccepted;

        going: PromptDoubleResult res = ed.Drag(this) as PromptDoubleResult;
            if (res.Status == PromptStatus.Keyword)
            {
                圆弧逆时针 = !圆弧逆时针;
                goto going;
            }
            else if (res.Status == PromptStatus.OK)
            {
                d = res.Value;
                return true;
            }
            return false;
        }
        bool GetDistance(string str, double DefaultValue, out double d, bool AllowNone = false, bool AllowNegative = false, bool AllowZero = false)
        {
            Point2d p = GetPoint2dLast();
            Point3d basept = new Point3d(p.X, p.Y, 0);
            d = DefaultValue;
            PromptDistanceOptions pOptions = new PromptDistanceOptions(str);
            pOptions.AllowNone = AllowNone;
            pOptions.AllowNegative = AllowNegative;
            pOptions.AllowZero = AllowZero;
            pOptions.Only2d = true;
            pOptions.UseDefaultValue = true;
            pOptions.DefaultValue = DefaultValue;
            pOptions.BasePoint = basept;
            pOptions.UseBasePoint = true;
            PromptDoubleResult res = Application.DocumentManager.MdiActiveDocument.Editor.GetDistance(pOptions);
            if (res.Status == PromptStatus.OK)
            {
                d = res.Value;
                return true;
            }
            return false;
        }

        bool JigGetPointFromEditor(string str, out Point2d d, bool AllowNone = false)
        {
            pJigInputType = JigInputType.点;
            d = new Point2d();
            pPointOptions.Keywords.Clear();
            pPointOptions.Message = str;
            pPointOptions.UserInputControls = 0;
            pPointOptions.UseBasePoint = false;
            if (AllowNone) pPointOptions.UserInputControls |= UserInputControls.NullResponseAccepted;

            PromptPointResult res = ed.Drag(this) as PromptPointResult;
            if (res.Status == PromptStatus.OK)
            {
                d = new Point2d(res.Value.X, res.Value.Y);
                return true;
            }
            return false;
        }
        bool JigGetAngleFromEditor(string str, out double d, bool 使用圆心 = false, bool AllowNone = false)
        {
            Point2d p = GetPoint2dLast();
            Point3d basept = new Point3d(p.X, p.Y, 0);
            if (使用圆心)
            {
                basept = new Point3d(圆心.X, 圆心.Y, 0);
            }
            d = 0;
            pAngleOptions.Keywords.Clear();
            pAngleOptions.Message = str;
            pAngleOptions.BasePoint = basept;
            pAngleOptions.UseBasePoint = true;
            pJigInputType = JigInputType.角度;
            pAngleOptions.UserInputControls = 0;
            if (AllowNone) pAngleOptions.UserInputControls |= UserInputControls.NullResponseAccepted;

            PromptDoubleResult res = ed.Drag(this) as PromptDoubleResult;
            if (res.Status == PromptStatus.OK)
            {
                d = res.Value;
                return true;
            }
            return false;
        }
        void AddLineLast(double L, double startWidth, double endWidth)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Polyline bt = (Polyline)tr.GetObject(pLineId, OpenMode.ForWrite);
                Point2d p = 圆弧起点;
                double ang = 圆弧切线方向;
                double x = p.X + L * Math.Cos(ang);
                double y = p.Y + L * Math.Sin(ang);
                p = new Point2d(x, y);
                bt.SetStartWidthAt(bt.NumberOfVertices - 1, startWidth);
                bt.SetEndWidthAt(bt.NumberOfVertices - 1, endWidth);
                bt.SetBulgeAt(bt.NumberOfVertices - 1, 0);
                bt.AddVertexAt(bt.NumberOfVertices, p, 0, endWidth, endWidth);
                tr.Commit();
            }
        }
        double ComputingBurgle(Point2d p2)
        {
            Point2d p1 = 圆弧起点;
            double dir = 圆弧切线方向;
            double Burgle = 0;
            double Ax = p1.X, Ay = p1.Y;
            double Cx = (p1.X + p2.X) / 2;
            double Cy = (p1.Y + p2.Y) / 2;
            double ang2 = Math.Atan2(p2.Y - p1.Y, p2.X - p1.X) + Math.PI / 2;
            double ang1 = dir + Math.PI / 2;
            double s = p2.GetDistanceTo(p1); ;
            //double s = Math.Sqrt((p2.Y - p1.Y) * (p2.Y - p1.Y) + (p2.X - p1.X) * (p2.X - p1.X));
            double Bx = Ax + s * Math.Cos(ang1);
            double By = Ay + s * Math.Sin(ang1);
            double Dx = Cx + s * Math.Cos(ang2);
            double Dy = Cy + s * Math.Sin(ang2);
            //求交点
            double temp = (Bx - Ax) * (Dy - Cy) - (By - Ay) * (Dx - Cx);
            if (Math.Abs(temp) > 1.0e-10)
            {
                double R = ((Ay - Cy) * (Dx - Cx) - (Ax - Cx) * (Dy - Cy)) / temp;

                double x = Ax + R * (Bx - Ax); // 交点(圆心)
                double y = Ay + R * (By - Ay);//交点(圆心)
                ang1 = Math.Atan2(p1.Y - y, p1.X - x);
                if (ang1 < 0) ang1 += Math.PI * 2;
                ang2 = Math.Atan2(p2.Y - y, p2.X - x);
                if (ang2 < 0) ang2 += Math.PI * 2;
                //顺  逆
                double ang = Math.Atan2(y - p1.Y, x - p1.X) - Math.PI / 2;
                if (ang < 0) ang += Math.PI * 2;
                if (Math.Abs(ang - dir) > Math.PI / 2) //顺  Burgle <0
                {
                    ang = ang1 - ang2;
                    if (ang < 0) ang += Math.PI * 2;
                    Burgle = -Math.Tan(ang / 4);
                }
                else //逆  Burgle >0
                {
                    ang = ang2 - ang1;
                    if (ang < 0) ang += Math.PI * 2;
                    Burgle = Math.Tan(ang / 4);
                }
            }
            return Burgle;
        }
        int 确定两圆交点()
        {
            double L = 圆拖线1.Center.DistanceTo(圆拖线2.Center);
            if (L > 圆拖线1.Radius + 圆拖线2.Radius)
            {
                return 0; //没交点
            }
            else if (Math.Abs(L - 圆拖线1.Radius - 圆拖线2.Radius) < 1.0e-10)
            {
                //一个交点
                double ang = Math.Atan2((圆拖线2.Center.Y - 圆拖线1.Center.Y) * (圆拖线2.Center.Y - 圆拖线1.Center.Y)
                    , (圆拖线2.Center.X - 圆拖线1.Center.X) * (圆拖线2.Center.X - 圆拖线1.Center.X));
                double x = 圆拖线1.Center.X + 圆拖线1.Radius * Math.Cos(ang);
                double y = 圆拖线1.Center.Y + 圆拖线1.Radius * Math.Sin(ang);
                两圆交点1 = new Point2d(x, y);
                return 1;
            }
            else
            {
                double K1 = (圆拖线2.Center.Y - 圆拖线1.Center.Y) / (圆拖线2.Center.X - 圆拖线1.Center.X);
                double K2 = -1 / K1;
                double x0 = 圆拖线1.Center.X + (圆拖线2.Center.X - 圆拖线1.Center.X) *
                    (圆拖线1.Radius * 圆拖线1.Radius - 圆拖线2.Radius * 圆拖线2.Radius + L * L) / (2 * L * L);
                double y0 = 圆拖线1.Center.Y + K1 * (x0 - 圆拖线1.Center.X);
                double R2 = 圆拖线1.Radius * 圆拖线1.Radius - (x0 - 圆拖线1.Center.X) * (x0 - 圆拖线1.Center.X)
                    - (y0 - 圆拖线1.Center.Y) * (y0 - 圆拖线1.Center.Y);
                double temp = Math.Sqrt(R2 / (1 + K2 * K2));
                double x1 = x0 - temp;
                double y1 = y0 + K2 * (x1 - x0);
                double x2 = x0 + temp;
                double y2 = y0 + K2 * (x2 - x0);
                两圆交点1 = new Point2d(x1, y1);
                两圆交点2 = new Point2d(x2, y2);
                return 2;
            }
        }
        bool 确定两射线交点(out Point2d p)
        {
            bool rt = false;
            p = new Point2d();
            double Ax = 射线1.BasePoint.X, Ay = 射线1.BasePoint.Y;
            double Bx = 射线1.SecondPoint.X, By = 射线1.SecondPoint.Y;
            double Cx = 射线2.BasePoint.X, Cy = 射线2.BasePoint.Y;
            double Dx = 射线2.SecondPoint.X, Dy = 射线2.SecondPoint.Y;
            //求交点
            double temp = (Bx - Ax) * (Dy - Cy) - (By - Ay) * (Dx - Cx);
            if (Math.Abs(temp) > 1.0e-10)
            {
                double R = ((Ay - Cy) * (Dx - Cx) - (Ax - Cx) * (Dy - Cy)) / temp;
                double x = Ax + R * (Bx - Ax); // 交点
                double y = Ay + R * (By - Ay);//交点
                p = new Point2d(x, y);
                rt = true;
            }
            return rt;
        }
        double ComputingBurgleBy3Point(Point2d p2)
        {
            double xa = 圆弧起点.X, ya = 圆弧起点.Y;
            double xb = 圆弧中点.X, yb = 圆弧中点.Y;
            double xc = p2.X, yc = p2.Y;
            double A = xb - xa;
            double B = yb - ya;
            double C = xc - xa;
            double D = yc - ya;
            double E = A * (xa + xb) + B * (ya + yb);
            double F = C * (xa + xc) + D * (ya + yc);
            double G = 2 * (A * (yc - yb) - B * (xc - xb));
            double Burgle = 0;
            //求圆心
            if (Math.Abs(G) > 1.0e-10)
            {
                double x = (D * E - B * F) / G; // 圆心
                double y = (A * F - C * E) / G;  //圆心
                double ang1 = Math.Atan2(圆弧起点.Y - y, 圆弧起点.X - x);
                if (ang1 < 0) ang1 += Math.PI * 2;
                double ang2 = Math.Atan2(p2.Y - y, p2.X - x);
                if (ang2 < 0) ang2 += Math.PI * 2;
                //顺  逆
                double ang = C * B - A * D; ;
                if (ang > 0) //顺  Burgle <0
                {
                    ang = ang1 - ang2;
                    if (ang < 0) ang += Math.PI * 2;
                    Burgle = -Math.Tan(ang / 4);
                }
                else //逆  Burgle >0
                {
                    ang = ang2 - ang1;
                    if (ang < 0) ang += Math.PI * 2;
                    Burgle = Math.Tan(ang / 4);
                }
            }
            return Burgle;
        }
        double ComputingBurgleBy圆心端点(ref Point2d p2)
        {

            double ang1 = Math.Atan2(圆弧起点.Y - 圆心.Y, 圆弧起点.X - 圆心.X);
            if (ang1 < 0) ang1 += Math.PI * 2;
            double ang2 = Math.Atan2(p2.Y - 圆心.Y, p2.X - 圆心.X);
            if (ang2 < 0) ang2 += Math.PI * 2;
            double ang = ang2 - ang1;
            if (圆弧逆时针 == false)
            {
                ang = ang1 - ang2;
            }
            if (ang < 0) ang += Math.PI * 2;
            double r = 圆心.GetDistanceTo(圆弧起点);
            //double r = Math.Sqrt((圆弧起点.Y - 圆心.Y) * (圆弧起点.Y - 圆心.Y) + (圆弧起点.X - 圆心.X) * (圆弧起点.X - 圆心.X));
            double x = 圆心.X + r * Math.Cos(ang2);
            double y = 圆心.Y + r * Math.Sin(ang2);
            p2 = new Point2d(x, y);
            double b = Math.Tan(ang / 4);
            if (圆弧逆时针 == false) b = -b;
            return b;
        }

        Point2d ComputingArcEndPointBy圆心(Point2d p2)
        {
            Point2d p = p2;
            double r = p2.GetDistanceTo(圆弧起点);
            //double r = Math.Sqrt((圆弧起点.X - p2.X) * (圆弧起点.X - p2.X) + (圆弧起点.Y - p2.Y) * (圆弧起点.Y - p2.Y));
            double ang = Math.Atan2(圆弧起点.Y - p2.Y, 圆弧起点.X - p2.X);
            if (ang < 0) ang += Math.PI * 2;
            if (圆弧逆时针)
            {
                ang += 圆弧包含角;
            }
            else
            {
                ang -= 圆弧包含角;
            }
            double x = p2.X + r * Math.Cos(ang);
            double y = p2.Y + r * Math.Sin(ang);
            return new Point2d(x, y);
        }
        Point2d ComputingArcEndPointBy圆心(double ang)
        {
            double r = 圆心.GetDistanceTo(圆弧起点);
            //double r = Math.Sqrt((圆弧起点.X - 圆心.X) * (圆弧起点.X - 圆心.X) + (圆弧起点.Y - 圆心.Y) * (圆弧起点.Y - 圆心.Y));
            double a = Math.Atan2(圆弧起点.Y - 圆心.Y, 圆弧起点.X - 圆心.X);
            if (a < 0) a += Math.PI * 2;
            if (圆弧逆时针)
            {
                ang = a + ang;
            }
            else
            {
                ang = a - ang;
            }
            double x = 圆心.X + r * Math.Cos(ang);
            double y = 圆心.Y + r * Math.Sin(ang);
            return new Point2d(x, y);
        }
        Point2d ComputingArcEndPointBy圆心弦长(double s, out double 包含角)
        {
            double r = 圆心.GetDistanceTo(圆弧起点);
            //double r = Math.Sqrt((圆弧起点.X - 圆心.X) * (圆弧起点.X - 圆心.X) + (圆弧起点.Y - 圆心.Y) * (圆弧起点.Y - 圆心.Y));
            包含角 = Math.Asin(s / 2 / r) * 2;
            double ang = Math.Atan2(圆弧起点.Y - 圆心.Y, 圆弧起点.X - 圆心.X);
            if (圆弧逆时针)
            {
                ang += 包含角;
            }
            else
            {
                ang -= 包含角;
            }
            double x = 圆心.X + r * Math.Cos(ang);
            double y = 圆心.Y + r * Math.Sin(ang);
            return new Point2d(x, y);
        }
        void 确定两圆中的指定交点(Point2d p, out Point2d 交点)
        {
            double s1 = p.GetDistanceTo(两圆交点1);
            double s2 = p.GetDistanceTo(两圆交点2);
            交点 = 两圆交点1;
            if (s1 > s2)
            {
                交点 = 两圆交点2;
            }
        }
        Point2d ComputingArcEndPointBy弦(double ang)
        {
            double x = 圆弧起点.X + 圆弧弦长 * Math.Cos(ang);
            double y = 圆弧起点.Y + 圆弧弦长 * Math.Sin(ang);
            return new Point2d(x, y);
        }
        Point2d ComputingArcEndPointBy弦(Point2d p)
        {
            double ang = Math.Atan2(p.Y - 圆弧起点.Y, p.X - 圆弧起点.X);
            double x = 圆弧起点.X + 圆弧弦长 * Math.Cos(ang);
            double y = 圆弧起点.Y + 圆弧弦长 * Math.Sin(ang);
            return new Point2d(x, y);
        }
        double ComputingBurgleBy半径端点(Point2d p)
        {
            double s = p.GetDistanceTo(圆弧起点) / 2;
            //double s = Math.Sqrt((p.Y - 圆弧起点.Y) * (p.Y - 圆弧起点.Y) + (p.X - 圆弧起点.X) * (p.X - 圆弧起点.X)) / 2;
            double sweepangle = Math.Asin(s / 圆弧半径) * 2;
            if (sweepangle < 0) sweepangle += Math.PI * 2; // 画大于半圆的圆弧
            return Math.Tan(sweepangle / 4);
        }
        Point2d ComputingArcEndPointBy半径曲度(double ang)
        {
            圆弧弦长 = 圆弧半径 * Math.Sin(圆弧包含角 / 2) * 2;
            double x = 圆弧起点.X + 圆弧弦长 * Math.Cos(ang);
            double y = 圆弧起点.Y + 圆弧弦长 * Math.Sin(ang);
            return new Point2d(x, y);
        }
        Point2d ComputingDirPoint()
        {
            double s = 输入距离;
            if (圆弧逆时针 == false) s = -s;
            double x = 圆弧起点.X + s * Math.Cos(圆弧切线方向);
            double y = 圆弧起点.Y + s * Math.Sin(圆弧切线方向);
            return new Point2d(x, y);
        }
        XmapLineStatus PressesArc()
        {
            显示鼠标拖线 = true;
            XmapLineStatus status = XmapLineStatus.OK;
            do
            {
                圆弧切线方向 = GetLastPointAndDir(out 圆弧起点);
                p动态模式 = 动态模式.两点加切线方向;
                pJigInputType = JigInputType.点;
                pPointOptions.UserInputControls = 0;
                pPointOptions.UserInputControls |= UserInputControls.NullResponseAccepted;

                pPointOptions.UseBasePoint = false;
                pPointOptions.Message = "\n指定圆弧的端点或";
                pPointOptions.Keywords.Clear();
                //[角度(A)/圆心(CE)/闭合(CL)/方向(D)/半宽(H)/直线(L)/半径(R)/第二个点(S)/放弃(U)/宽度(W)]:
                pPointOptions.Keywords.Add("U", "U", "放弃(U)");
                pPointOptions.Keywords.Add("H", "H", "半宽(H)");
                pPointOptions.Keywords.Add("L", "L", "直线(L)");
                pPointOptions.Keywords.Add("T", "T", "切线(T)");
                pPointOptions.Keywords.Add("W", "W", "宽度(W)");
                pPointOptions.Keywords.Add("A", "A", "角度(A)");
                pPointOptions.Keywords.Add("CE", "CE", "圆心(CE)");
                pPointOptions.Keywords.Add("CL", "CL", "闭合(CL)");
                pPointOptions.Keywords.Add("D", "D", "方向(D)");
                pPointOptions.Keywords.Add("R", "R", "半径(R)");
                pPointOptions.Keywords.Add("S", "S", "第二个点(S)");
                pPointOptions.Keywords.Add("Q", "Q", "前段反向(Q)");
                pPointOptions.Keywords.Add("Z", "Z", "倒转(Z)");
                res = ed.Drag(this) as PromptPointResult;
                if (res.Status == PromptStatus.Keyword)
                {
                    if (res.StringResult == "H") // 半宽
                    {
                        if (PressesH() == false) status = XmapLineStatus.Cancel;
                    }
                    else if (res.StringResult == "W") // 宽度(W)
                    {
                        if (PressesW() == false) status = XmapLineStatus.Cancel;
                    }
                    else if (res.StringResult == "L") // 直线(L)
                    {
                        SetBulgeLast(0);
                        拖线_SetBurgle(0);
                        status = XmapLineStatus.Line;
                        break;
                    }
                    else if (res.StringResult == "U") // 放弃(U)
                    {
                        bool IsLinemde;
                        PressesU(out IsLinemde);
                        if (IsLinemde)
                        {
                            status = XmapLineStatus.Line;
                            break;
                        }
                    }
                    else if (res.StringResult == "Z") // 倒转(Z)
                    {
                        Reverse();
                        status = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "CL") // 闭合(CL)
                    {
                        Point2d p = GetPoint2dFirst();
                        double b = ComputingBurgle(p);
                        SetBulgeLast(b);
                        status = XmapLineStatus.Close;
                        break;
                    }
                    else if (res.StringResult == "S") // "第二个点(S)"
                    {
                        p动态模式 = 动态模式.直线;
                        拖线_SetFirstPoint(圆弧起点);
                        拖线_SetBurgle(0);
                        if (JigGetPointFromEditor("指定圆弧上的第二个点", out 圆弧中点, true))
                        {
                            p动态模式 = 动态模式.三点;
                            Point2d p;
                            if (JigGetPointFromEditor("指定圆弧的端点", out p, true)) //用Jig实现动态
                            {
                                double b = ComputingBurgleBy3Point(p);
                                SetBulgeLast(b);
                                AddVertexLast(p, 0, startWidth, endWidth);
                            }
                        }
                    }
                    else if (res.StringResult == "A") //角度(A)
                    {
                        处理包含角();
                        status = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "CE") //圆心(CE)
                    {
                        处理圆心();
                        status = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "D") //方向(D)
                    {
                        p动态模式 = 动态模式.无;
                        SetBulgeLast(0);
                        拖线_SetBurgle(0);
                        double d;
                        if (JigGetAngleFromEditor("指定圆弧的起点切向", out d, false, true))
                        {
                            圆弧切线方向 = d;
                            p动态模式 = 动态模式.两点加切线方向;
                            Point2d pt;
                            if (JigGetPointFromEditor("指定圆弧的端点", out pt, true))  // 用Jig实现动态
                            {
                                double b = ComputingBurgle(pt);
                                SetBulgeLast(b);
                                AddVertexLast(pt, 0, startWidth, endWidth);
                            }
                        }
                        status = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "R") //半径(R)
                    {
                        处理半径();
                        status = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "T") //切线(T)
                    {
                        圆弧切线方向 = GetLastPointAndDir(out 圆弧起点);
                        p动态模式 = 动态模式.方向直线;
                        SetBulgeLast(0);
                        拖线_SetBurgle(0);
                        double L = 0;
                        if (JigGetDirLength("指定直线的长度", out L) == false)
                        {
                            break;
                        }
                        if (圆弧逆时针 == false) L = -L;
                        AddLineLast(L, startWidth, endWidth);
                        status = XmapLineStatus.OK;
                    }
                    else if (res.StringResult == "Q") //前段反向(Q)
                    {
                        double b = GetBulgeLast(-1);
                        if (b == 0)
                        {
                            ed.WriteMessage("\n非圆弧段！");
                        }
                        else
                        {
                            SetBulgeLast(-b, -1);

                        }
                        status = XmapLineStatus.OK;
                    }
                }
                else if (res.Status == PromptStatus.OK)
                {
                    status = XmapLineStatus.OK;
                    Point2d p = new Point2d(res.Value.X, res.Value.Y);
                    double b = ComputingBurgle(p);
                    SetBulgeLast(b);
                    AddVertexLast(p, 0, startWidth, endWidth);
                }
                else if (res.Status == PromptStatus.None || res.Status == PromptStatus.Other)
                {
                    status = XmapLineStatus.None;
                }
                else if (res.Status == PromptStatus.Cancel || res.Status == PromptStatus.Error)
                {
                    status = XmapLineStatus.Cancel;
                }
            } while (status >= XmapLineStatus.OK);
            显示鼠标拖线 = false;
            return status;
        }
        void 处理包含角()
        {
            圆弧逆时针 = true;
            p动态模式 = 动态模式.无;
            拖线_SetFirstPoint(圆弧起点);
            if (JigGetAngleFromEditor("指定包含角", out 圆弧包含角, false, true))
            {
                double Bulge = Math.Tan(圆弧包含角 / 4);
                SetBulgeLast(Bulge);//设置曲度
                拖线_SetBurgle(Bulge);
                pJigInputType = JigInputType.点;
                pPointOptions.Keywords.Clear();
                pPointOptions.UseBasePoint = false;
                pPointOptions.UserInputControls = 0;
                pPointOptions.UserInputControls |= UserInputControls.NullResponseAccepted;

                pPointOptions.Message = "\n指定圆弧的端点或";  //[圆心(CE)/半径(R)]
                pPointOptions.Keywords.Add("CE", "CE", "圆心(CE)");
                pPointOptions.Keywords.Add("R", "R", "半径(R)");
                pPointOptions.Keywords.Add("F", "F", "反向(F)");

            going: p动态模式 = 动态模式.曲度加端点;
                res = ed.Drag(this) as PromptPointResult;
                if (res.Status == PromptStatus.Keyword)
                {
                    if (res.StringResult == "CE") //圆心(CE)  指定圆弧的圆心
                    {
                        p动态模式 = 动态模式.曲度加圆心;
                        Point2d p;
                        if (JigGetPointFromEditor("指定圆弧的圆心", out p, true))
                        {
                            p = ComputingArcEndPointBy圆心(p);
                            AddVertexLast(p, 0, startWidth, endWidth);
                        }
                    }
                    else if (res.StringResult == "R") //半径(R)
                    {
                        double r;
                        p动态模式 = 动态模式.无;
                        if (JigGetLength("指定圆弧的半径", out r, true))
                        {
                            圆弧弦长 = Math.Abs(2 * r * Math.Sin(圆弧包含角 / 2));
                            p动态模式 = 动态模式.曲度加半径;
                            if (JigGetAngleFromEditor("指定圆弧的弦方向", out r, false, true))
                            {
                                Point2d p = ComputingArcEndPointBy弦(r);
                                AddVertexLast(p, 0, startWidth, endWidth);
                            }
                        }
                    }
                    else if (res.StringResult == "F") //反方向
                    {
                        圆弧逆时针 = !圆弧逆时针;
                        if (圆弧逆时针)
                        {
                            SetBulgeLast(Bulge);//设置曲度
                            拖线_SetBurgle(Bulge);
                        }
                        else
                        {
                            SetBulgeLast(-Bulge);//设置曲度
                            拖线_SetBurgle(-Bulge);
                        }
                        goto going;
                    }
                }
                else if (res.Status == PromptStatus.OK)
                {
                    Point2d p = new Point2d(res.Value.X, res.Value.Y);
                    AddVertexLast(p, 0, startWidth, endWidth);
                }
            }
            p动态模式 = 动态模式.两点加切线方向;
        }
        void 处理圆心()
        {
            圆弧逆时针 = true;
            p动态模式 = 动态模式.无;
            拖线_SetFirstPoint(圆弧起点);
            if (JigGetPointFromEditor("指定圆弧的圆心", out 圆心, true))
            {
                pJigInputType = JigInputType.点;
                pPointOptions.Keywords.Clear();
                pPointOptions.UseBasePoint = false;
                pPointOptions.UserInputControls = UserInputControls.NullResponseAccepted;
                pPointOptions.Message = "\n指定圆弧的端点或";  //角度(A)/长度(L)
                pPointOptions.Keywords.Add("A", "A", "角度(A)");
                pPointOptions.Keywords.Add("L", "L", "长度(L)");
                pPointOptions.Keywords.Add("F", "F", "反向(F)");
                p动态模式 = 动态模式.圆心加端点;
                鼠标拖线.SetPointAt(0, 圆心); //从圆心显示拖线
                长度尺寸.XLine1Point = new Point3d(圆心.X, 圆心.Y, 0); // 尺寸从圆心显示
            going: res = ed.Drag(this) as PromptPointResult;
                if (res.Status == PromptStatus.Keyword)
                {
                    if (res.StringResult == "A") //角度(A)
                    {
                        double p;
                        p动态模式 = 动态模式.圆心加曲度;
                        if (JigGetAngleFromEditor("指定包含角", out p, true, true))
                        {
                            double b = Math.Tan(p / 4);
                            if (圆弧逆时针 == false) b = -b;
                            SetBulgeLast(b);//设置曲度
                            Point2d pt = ComputingArcEndPointBy圆心(p);
                            AddVertexLast(pt, 0, startWidth, endWidth);
                        }
                    }
                    else if (res.StringResult == "L") //长度
                    {
                        p动态模式 = 动态模式.圆心加长度;
                        double r;
                        鼠标拖线.SetPointAt(0, 圆弧起点); //从圆心显示拖线
                        长度尺寸.XLine1Point = new Point3d(圆弧起点.X, 圆弧起点.Y, 0); // 尺寸从圆心显示
                        if (JigGetLength("指定弦长", out r, true))
                        {
                            double ang;
                            Point2d p = ComputingArcEndPointBy圆心弦长(r, out ang);
                            double b = Math.Tan(ang / 4);
                            if (圆弧逆时针 == false) b = -b;
                            SetBulgeLast(b);//设置曲度
                            AddVertexLast(p, 0, startWidth, endWidth);
                        }
                    }
                    else if (res.StringResult == "F") //绘制方向
                    {
                        圆弧逆时针 = !圆弧逆时针;
                        goto going;
                    }
                }
                else if (res.Status == PromptStatus.OK)
                {
                    Point2d p = new Point2d(res.Value.X, res.Value.Y);
                    double b = ComputingBurgleBy圆心端点(ref p);
                    SetBulgeLast(b);
                    AddVertexLast(p, 0, startWidth, endWidth);
                }
            }
            p动态模式 = 动态模式.两点加切线方向;
        }
        void 处理半径()
        {
            圆弧逆时针 = true;
            p动态模式 = 动态模式.无;
            拖线_SetFirstPoint(圆弧起点);
            if (JigGetLength("指定圆弧的半径", out 圆弧半径, true))
            {
            going: p动态模式 = 动态模式.半径加端点;
                pJigInputType = JigInputType.点;
                pPointOptions.Keywords.Clear();
                pPointOptions.UseBasePoint = false;
                pPointOptions.UserInputControls = 0;
                pPointOptions.UserInputControls |= UserInputControls.NullResponseAccepted;

                if (圆弧逆时针)
                    pPointOptions.Message = "\n指定逆时针圆弧的端点或";
                else
                    pPointOptions.Message = "\n指定顺时针圆弧的端点或";
                pPointOptions.Keywords.Add("A", "A", "角度(A)");
                pPointOptions.Keywords.Add("F", "F", "反向(F)");
                res = ed.Drag(this) as PromptPointResult;
                if (res.Status == PromptStatus.Keyword)
                {
                    if (res.StringResult == "A") //角度(A)
                    {
                        p动态模式 = 动态模式.无;
                        拖线_SetFirstPoint(圆弧起点);
                        if (JigGetAngleFromEditor("指定包含角", out 圆弧包含角, false, true))
                        {
                            double p = Math.Tan(圆弧包含角 / 4);
                            if (圆弧逆时针 == false) p = -p;
                            SetBulgeLast(p);//设置曲度
                            拖线_SetBurgle(p);

                            p动态模式 = 动态模式.半径加曲度;
                            if (JigGetAngleFromEditor("指定圆弧的弦方向", out p, false, true))  //动态
                            {
                                Point2d pt = ComputingArcEndPointBy半径曲度(p);
                                AddVertexLast(pt, 0, startWidth, endWidth);
                            }
                        }
                    }
                    else if (res.StringResult == "F") //绘制方向
                    {
                        圆弧逆时针 = !圆弧逆时针;
                        goto going;
                    }
                }
                else if (res.Status == PromptStatus.OK)
                {
                    Point2d p = new Point2d(res.Value.X, res.Value.Y);
                    double b = ComputingBurgleBy半径端点(p);
                    if (圆弧逆时针 == false) b = -b;
                    SetBulgeLast(b);
                    AddVertexLast(p, 0, startWidth, endWidth);
                }
            }
            p动态模式 = 动态模式.两点加切线方向;
        }
        bool 更新拖拽线的位置()
        {
            Point2d p = new Point2d(当前鼠标位置.X, 当前鼠标位置.Y);
            if (p动态模式 == 动态模式.无)
            {
                return false;
            }
            else if (p动态模式 == 动态模式.直线)
            {
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.两点加切线方向)
            {
                拖线_SetEndPoint(p);
                double b = ComputingBurgle(p);
                拖线_SetBurgle(b);
            }
            else if (p动态模式 == 动态模式.方向直线)
            {
                p = ComputingDirPoint();
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.三点)
            {
                拖线_SetEndPoint(p);
                double b = ComputingBurgleBy3Point(p);
                拖线_SetBurgle(b);
            }
            else if (p动态模式 == 动态模式.曲度加端点)
            {
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.曲度加圆心)
            {
                p = ComputingArcEndPointBy圆心(p);
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.曲度加半径)
            {
                p = ComputingArcEndPointBy弦(输入角度);
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.圆心加端点)
            {
                double b = ComputingBurgleBy圆心端点(ref p);
                拖线_SetBurgle(b);
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.半径加端点)
            {
                double b = ComputingBurgleBy半径端点(p);
                if (圆弧逆时针 == false) b = -b;
                拖线_SetBurgle(b);
                拖线_SetEndPoint(p);
            }
            else if (p动态模式 == 动态模式.半径加曲度)
            {
                if (输入角度 < 0) 输入角度 += Math.PI * 2;
                Point2d pt = ComputingArcEndPointBy半径曲度(输入角度);
                拖线_SetEndPoint(pt);
            }
            else if (p动态模式 == 动态模式.圆心加曲度)
            {
                if (输入角度 < 0) 输入角度 += Math.PI * 2;
                double b = Math.Tan(输入角度 / 4);
                if (圆弧逆时针 == false) b = -b;
                拖线_SetBurgle(b);//设置曲度
                Point2d pt = ComputingArcEndPointBy圆心(输入角度);
                拖线_SetEndPoint(pt);
            }
            else if (p动态模式 == 动态模式.圆心加长度)
            {
                double ang;
                Point2d pt = ComputingArcEndPointBy圆心弦长(输入距离, out ang);
                double b = Math.Tan(ang / 4);
                if (圆弧逆时针 == false) b = -b;
                拖线_SetBurgle(b);//设置曲度
                拖线_SetEndPoint(pt);
            }
            else if (p动态模式 == 动态模式.隔一垂点)
            {
                Point2d 垂点;
                if (计算垂点(p, out 垂点))
                {
                    拖线对象.SetPointAt(1, 垂点);
                    拖线对象.SetPointAt(2, p);
                }
                else
                {
                    拖线对象.SetPointAt(1, p);
                    拖线对象.SetPointAt(2, p);
                }
            }
            else if (p动态模式 == 动态模式.两圆交点)
            {
                确定两圆中的指定交点(p, out p);
                拖线_SetEndPoint(p);
            }
            return true;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            try
            {
                if (pJigInputType == JigInputType.点)
                {
                    PromptPointResult res = prompts.AcquirePoint(pPointOptions);
                    if (res.Value != 当前鼠标位置)
                    {
                        当前鼠标位置 = res.Value;
                    }
                    else
                    {
                        return SamplerStatus.NoChange;
                    }
                    if (res.Status == PromptStatus.Cancel || res.Status == PromptStatus.Error)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else if (res.Status == PromptStatus.Other)  // 改变了 尺寸数字
                    {
                        return SamplerStatus.OK;
                    }
                    else if (res.Status == PromptStatus.None)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else if (res.Status == PromptStatus.Modeless)
                    {
                        return SamplerStatus.OK;
                    }
                    else
                    {
                        return SamplerStatus.OK;
                    }
                }
                else if (pJigInputType == JigInputType.角度)
                {
                    拖线_SetEndPoint(拖线对象.GetPoint2dAt(0)); // 消除旧拖线圆弧
                    PromptDoubleResult res = prompts.AcquireAngle(pAngleOptions);
                    if (res.Value != 输入角度)
                    {
                        输入角度 = res.Value;
                    }
                    else
                    {
                        return SamplerStatus.NoChange;
                    }
                    if (res.Status == PromptStatus.Cancel || res.Status == PromptStatus.Error)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else if (res.Status == PromptStatus.None)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else
                    {
                        return SamplerStatus.OK;
                    }
                }
                else if (pJigInputType == JigInputType.距离)
                {
                    拖线_SetEndPoint(拖线对象.GetPoint2dAt(0)); // 消除旧拖线圆弧

                    PromptDoubleResult res = prompts.AcquireDistance(pDistanceOptions);
                    if (res.Value != 输入距离)
                    {
                        输入距离 = res.Value;
                    }
                    else
                    {
                        return SamplerStatus.NoChange;
                    }
                    if (res.Status == PromptStatus.Cancel || res.Status == PromptStatus.Error)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else if (res.Status == PromptStatus.None)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else
                    {
                        return SamplerStatus.OK;
                    }
                }
                else
                {
                    拖线_SetEndPoint(拖线对象.GetPoint2dAt(0)); // 消除旧拖线圆弧

                    PromptResult res = prompts.AcquireString(pStringOptions);
                    if (res.StringResult != 输入字符串)
                    {
                        输入字符串 = res.StringResult;
                    }
                    else
                    {
                        return SamplerStatus.NoChange;
                    }
                    if (res.Status == PromptStatus.Cancel || res.Status == PromptStatus.Error)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else if (res.Status == PromptStatus.None)
                    {
                        return SamplerStatus.Cancel;
                    }
                    else
                    {
                        return SamplerStatus.OK;
                    }
                }
            }
            catch (System.Exception)
            {
                return SamplerStatus.OK;
            }
        }

        protected override bool WorldDraw(Autodesk.AutoCAD.GraphicsInterface.WorldDraw draw)
        {
            if (更新拖拽线的位置())
            {
                draw.Geometry.Draw(拖线对象);
            }
            if (显示鼠标拖线)
            {
                draw.Geometry.Draw(鼠标拖线);
            }
            if (显示圆1拖线)
            {
                draw.Geometry.Draw(圆拖线1);
            }
            if (显示圆2拖线)
            {
                draw.Geometry.Draw(圆拖线2);
            }
            if (显示射线1拖线)
            {
                draw.Geometry.Draw(射线1);
            }
            if (显示射线2拖线)
            {
                draw.Geometry.Draw(射线2);
            }
            return true;

        }
        protected override DynamicDimensionDataCollection GetDynamicDimensionData(double dimScale)
        {
            base.GetDynamicDimensionData(dimScale);
            return 动态尺寸数据集合;
        }
        double GetCurrentViewHeight()
        {
            using (ViewTableRecord acView = ed.GetCurrentView())
            {
                return acView.Height;
            }
        }
        protected override void OnDimensionValueChanged(DynamicDimensionChangedEventArgs e)
        {
            尺寸_Index = e.Index;
            尺寸_Value = e.Value;
            base.OnDimensionValueChanged(e);
        }
    }
    enum 动态模式
    {
        无,
        直线,
        方向直线,
        两点加切线方向,
        三点,
        曲度加端点,
        曲度加圆心,
        曲度加半径,
        圆心加端点,
        圆心加曲度,
        圆心加长度,
        半径加端点,
        半径加曲度,
        隔一垂点,
        两圆交点
    }
    enum JigInputType
    {
        点,
        角度,
        距离,
        字符串
    }
}