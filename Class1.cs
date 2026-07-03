using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;
//using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;
using System.Windows.Media;
[assembly: ExtensionApplication(typeof(测绘插件.MyRibbonInitializer))]

namespace 测绘插件
{
    /// <summary>
    /// 插件初始化类：负责在AutoCAD启动后创建Ribbon工具条
    /// </summary>
    public class MyRibbonInitializer: IExtensionApplication
    {
        public void Initialize()
        {
            // 订阅Idle事件，确保AutoCAD主窗口加载完毕后再创建Ribbon
            Application.Idle += OnApplicationIdle;
        }

        public void Terminate()
        {
            // 插件卸载时清理事件
            Application.Idle -= OnApplicationIdle;
        }

        private void OnApplicationIdle(object sender, EventArgs e)
        {
            // 只执行一次，执行后立刻取消订阅
            Application.Idle -= OnApplicationIdle;

            // 创建Ribbon工具条
            CreateRibbon();
        }

        /// <summary>
        /// 创建Ribbon选项卡、面板和按钮
        /// </summary>
        /// 

        [CommandMethod("创建选项卡")]
        public void CreateRibbon()
        {
            try
            {
                // 获取AutoCAD的Ribbon控件
                RibbonControl ribbon = ComponentManager.Ribbon;


                // 检查是否已经创建过（避免重复加载插件时报错）
                foreach (RibbonTab tab in ribbon.Tabs)
                {
                    if (tab.Id == "MyCustomToolsTab")
                    {
                        Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n工具条已存在，跳过创建");
                        return;
                    }
                }

                // ===== 1. 创建自定义选项卡 =====
                RibbonTab myTab = new RibbonTab
                {
                    Title = "我的工具",
                    Id = "MyCustomToolsTab"
                };
                ribbon.Tabs.Add(myTab);

                // ===== 2. 创建第一个面板：绘图工具 =====
                RibbonPanelSource panelSource1 = new RibbonPanelSource
                {
                    Title = "展点工具"
                };

                RibbonPanel panel1 = new RibbonPanel
                {
                    Source = panelSource1
                };
                myTab.Panels.Add(panel1);

               

                // 按钮1 展高程点
                RibbonButton btn1 = CreateButton(
                    "展高程点",
                    "展点高程",
                    "ZGCD",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.9.png");
                panelSource1.Items.Add(btn1);

                // 分隔符
                panelSource1.Items.Add(new RibbonSeparator());

                // 按钮3：展点号
                RibbonButton btn2 = CreateButton(
                    "展点号",
                    "展点号",
                    "ImportPoints",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.8.png"
                    );
                panelSource1.Items.Add(btn2);
                // 按钮4：展点导出
                RibbonButton btn3 = CreateButton(
                    "导出点",
                    "导出点",
                    "ExportPoints",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.12.png"
                    );
                panelSource1.Items.Add(btn3);
                // ===== 3. 创建第二个面板：图层工具 =====
                RibbonPanelSource panelSource2 = new RibbonPanelSource
                {
                    Title = "绘图工具"
                };

                RibbonPanel panel2 = new RibbonPanel
                {
                    Source = panelSource2
                };
                myTab.Panels.Add(panel2);
                // 按钮4：绘制直线
                RibbonButton btn4 = CreateButton(
                    "测绘多段线",
                    "具有交会功能的多段线",
                    "XPline",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.10.png");
                panelSource2.Items.Add(btn4);

                // 按钮5
                RibbonButton btn5 = CreateButton(
                    "坐标标注",
                    "标注选定点的坐标",
                    "LabelCoord",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.15.png");
                panelSource2.Items.Add(btn5);


                // 按钮6
                RibbonButton btn6 = CreateButton(
                    "坡度计算",
                    "指定两点计算坡度",
                    "Slope",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.5.png");
                panelSource2.Items.Add(btn6);


                // 按钮7：计算方位角
                RibbonButton btn7 = CreateButton(
                    "方位角",
                    "指定两点计算方位角",
                    "Azimuth",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.2.png");
                panelSource2.Items.Add(btn7);


                RibbonButton btn15 = CreateButton(
                    "坐标改正",
                    "根据已知点改正坐标",
                    "CoordAdj",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.7.png");
                panelSource2.Items.Add(btn15);



                // 按钮8：面积标注
                RibbonButton btn8 = CreateButton(
                    "面积标注",
                    "标注指定闭合多段线面积",
                    "AreaCalc",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.4.png");
                panelSource2.Items.Add(btn8);

                // 按钮9：绘制示坡线
                RibbonButton btn9 = CreateButton(
                    "示坡线",
                    "两线之间绘制示坡线",
                    "spx2",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.6.png");
                panelSource2.Items.Add(btn9);

                // 按钮10：绘制断面图
                RibbonButton btn10 = CreateButton(
                    "断面图",
                    "统计断面图",
                    "DMT",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.1.png");
                panelSource2.Items.Add(btn10);

                // 按钮11：统计断面图
                RibbonButton btn11 = CreateButton(
                    "断面体积计算",
                    "统计断面图",
                    "volclc",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.3.png");
                panelSource2.Items.Add(btn11);

                RibbonButton btn12 = CreateButton(
                    "快速创建表格",
                    "创建表格",
                    "QTABLE",
                    RibbonItemSize.Large,
                    "测绘插件.Resources.a.png");
                panelSource2.Items.Add(btn12);























                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n自定义工具条加载成功！");
            }
            catch (System.Exception ex)
            {
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n创建工具条时出错: {ex.Message}");
            }
        }

        /// <summary>
        /// 辅助方法：快速创建一个Ribbon按钮
        /// </summary>
        private RibbonButton CreateButton(string text, string tooltip, string commandName,
                                   RibbonItemSize size, string resourceName = null)
        {

            RibbonButton button = new RibbonButton
            {
                Text = text,
                Name = commandName.Replace("_", ""),
                ShowText = true,
                Size = size,
                Orientation = System.Windows.Controls.Orientation.Vertical,
                ToolTip = tooltip
            };

            if (resourceName != null)

            {//加载图标
                ImageSource icon = LoadImageFromEmbeddedResource(resourceName);
                if (icon != null)
                {
                    button.Image = icon;
                    button.LargeImage = icon;
                }
            }
            button.CommandHandler = new RibbonCommandHandler(commandName);
            return button;



        }

        private ImageSource LoadImageFromEmbeddedResource(string resourceName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();

                using (Stream stream = asm.GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                    {
                        Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                            $"\n未找到嵌入资源: {resourceName}");
                        return null;
                    }

                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = stream;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();  // 允许跨线程使用
                    return bmp;
                }
            }
            catch (System.Exception ex)
            {
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n加载图标失败 [{resourceName}]: {ex.Message}");
                return null;
            }
        }
    }
    /// <summary>
    /// Ribbon按钮的命令处理器
    /// </summary>
    public class RibbonCommandHandler : System.Windows.Input.ICommand
    {
        private readonly string _commandName;

        public RibbonCommandHandler(string commandName)
        {
            _commandName = commandName;
        }

        public bool CanExecute(object parameter)
        {
            return true;
        }

        // 此事件在Ribbon按钮中通常不需要，保留空实现即可
        public event EventHandler CanExecuteChanged;

        public void Execute(object parameter)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc != null)
            {
                // 向AutoCAD命令行发送命令，使按钮能触发自定义命令
                doc.SendStringToExecute(_commandName + " ", true, false, true);
            }
        }





    }



}
