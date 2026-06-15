using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using System.Reflection;

/// <summary>
/// 修正后的COM工具条创建
/// </summary>
public class FixedComToolbarCreator
{
    [CommandMethod("创建工具条")]
    public void CreateToolbarFixed()
    {
        try
        {
            // 获取AutoCAD应用程序COM对象
            object acadApp = Application.AcadApplication;

            // 使用反射获取MenuGroups属性
            object menuGroups = acadApp.GetType().InvokeMember(
                "MenuGroups",
                BindingFlags.GetProperty,
                null,
                acadApp,
                null);

            string groupName = "MyTools";
            object menuGroup = null;

            // 首先尝试获取已存在的MenuGroup
            try
            {
                menuGroup = menuGroups.GetType().InvokeMember(
                    "Item",
                    BindingFlags.InvokeMethod,  // 注意：Item是方法，不是属性
                    null,
                    menuGroups,
                    new object[] { 0 });  // 使用索引而不是名称
            }
            catch { }

            // 如果不存在，需要先创建临时CUI文件并加载
            if (menuGroup == null)
            {
                // 创建临时CUI内容
                string tempCuiPath = CreateTempCuiFile(groupName);

                // 使用Load方法加载CUI文件
                menuGroup = menuGroups.GetType().InvokeMember(
                    "Load",
                    BindingFlags.InvokeMethod,
                    null,
                    menuGroups,
                    new object[] { tempCuiPath, true });  // Load(文件名, 是否只读)
            }

            if (menuGroup == null)
            {
                Application.DocumentManager.MdiActiveDocument?.Editor
                    .WriteMessage("\n无法创建或加载MenuGroup");
                return;
            }

            // 获取Toolbars集合
            object toolbars = menuGroup.GetType().InvokeMember(
                "Toolbars",
                BindingFlags.GetProperty,
                null,
                menuGroup,
                null);

            // 删除已存在的工具条
            try
            {
                object existingToolbar = toolbars.GetType().InvokeMember(
                    "Item",
                    BindingFlags.InvokeMethod,
                    null,
                    toolbars,
                    new object[] { "我的工具" });

                existingToolbar.GetType().InvokeMember(
                    "Delete",
                    BindingFlags.InvokeMethod,
                    null,
                    existingToolbar,
                    null);
            }
            catch { }

            // 创建新工具条
            object toolbar = toolbars.GetType().InvokeMember(
                "Add",
                BindingFlags.InvokeMethod,
                null,
                toolbars,
                new object[] { "我的工具" });

            // 添加按钮
            AddToolbarButton(toolbar, 0, "展高程", "", "ZGCD ", "测绘插件.Resources.9.png");
            AddToolbarButton(toolbar, 1, "展点号", "", "ImportPoints ", "测绘插件.Resources.8.png");
            AddToolbarButton(toolbar, 2, "导出点", "", "ExportPoints ", "测绘插件.Resources.12.png");

            // 添加分隔符
            toolbar.GetType().InvokeMember(
                "AddSeparator",
                BindingFlags.InvokeMethod,
                null,
                toolbar,
                new object[] { 3 });

            AddToolbarButton(toolbar, 3, "测绘线", "", "XPline ", "测绘插件.Resources.10.png");
            AddToolbarButton(toolbar, 4, "方位角", "", "Azimuth ", "测绘插件.Resources.2.png");
            AddToolbarButton(toolbar, 5, "面积", "", "Areacalc ", "测绘插件.Resources.4.png");
            AddToolbarButton(toolbar, 6, "坐标", "", "LabelCoord ", "测绘插件.Resources.15.png");
            AddToolbarButton(toolbar, 7, "示坡线", "", "SPX2 ", "测绘插件.Resources.6.png");
            
            AddToolbarButton(toolbar, 8, "坡度", "", "Slope ", "测绘插件.Resources.5.png");

            AddToolbarButton(toolbar, 9, "断面图", "", "DMT ", "测绘插件.Resources.1.png");
            AddToolbarButton(toolbar, 10, "断面统计", "", "volclc ", "测绘插件.Resources.3.png");
            AddToolbarButton(toolbar, 11, "坐标改正", "", "CoordAdj ", "测绘插件.Resources.7.png");



            // 显示工具条
            toolbar.GetType().InvokeMember(
                "Visible",
                BindingFlags.SetProperty,
                null,
                toolbar,
                new object[] { true });

            // 浮动显示
            //toolbar.GetType().InvokeMember(
            //    "Float",
            //    BindingFlags.InvokeMethod,
            //    null,
            //    toolbar,
            //    new object[] { 0, 0, 0, 1 });  // Top, Left, TopRows, FloatingRows

            Application.DocumentManager.MdiActiveDocument?.Editor
                .WriteMessage("\n工具条创建成功！");
        }
        catch (System.Exception ex)
        {
            Application.DocumentManager.MdiActiveDocument?.Editor
                .WriteMessage($"\n创建失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 创建临时CUI文件用于加载MenuGroup
    /// </summary>
    private string CreateTempCuiFile(string groupName)
    {
        string tempPath = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"{groupName}.cui");

        // 创建基本的CUI XML内容
        string cuiContent = $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<CustomizationSection xmlns=""http://www.autodesk.com/cui/2009"">
  <MenuGroup Name=""{groupName}"" ItemName=""{groupName}"">
    <MenuGroupVersion Major=""1"" Minor=""1""/>
  </MenuGroup>
</CustomizationSection>";

        System.IO.File.WriteAllText(tempPath, cuiContent, System.Text.Encoding.UTF8);

        return tempPath;
    }

    /// <summary>
    /// 添加工具条按钮
    /// </summary>
    private void AddToolbarButton(
    object toolbar,
    int index,
    string name,
    string description,
    string macro,
    string resourceName)  // 嵌入式资源名称
    {
        try
        {
            var button = toolbar.GetType().InvokeMember(
                "AddToolbarButton",
                BindingFlags.InvokeMethod,
                null,
                toolbar,
                new object[] { index, name, description, macro });

            if (button != null && !string.IsNullOrEmpty(resourceName))
            {
                // 从嵌入资源提取图标
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                using (var stream = assembly.GetManifestResourceStream(resourceName))
                {
                    if (stream != null)
                    {
                        // 保存为临时文件
                        string tempPath = System.IO.Path.Combine(
                            System.IO.Path.GetTempPath(),
                            $"{name}_icon.bmp");

                        using (var fileStream = System.IO.File.Create(tempPath))
                        {
                            stream.CopyTo(fileStream);
                        }

                        // 设置图标
                        button.GetType().InvokeMember(
                            "SetBitmaps",
                            BindingFlags.InvokeMethod,
                            null,
                            button,
                            new object[] { tempPath, tempPath });

                        // 清理临时文件
                        System.IO.File.Delete(tempPath);
                    }
                }
            }
        }
        catch (System.Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"添加按钮失败: {ex.Message}");
        }
    }
}