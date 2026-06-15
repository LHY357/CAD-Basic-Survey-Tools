using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;




namespace 测绘插件
{


    public class autoload
    {



        [CommandMethod("自动加载")]
        public void Load()
        {
          自动加载.RegisterMyApp();



        }
        [CommandMethod("取消自动加载")]
        public void UnLoad()
        {
            自动加载.UnregisterMyApp();
        }














    }
    class 自动加载
    {
        static public void RegisterMyApp()
        {
            // 获得 AutoCAD 应用程序注册表键Get the AutoCAD Applications key
            string sProdKey = HostApplicationServices.Current.UserRegistryProductRootKey;
            string sAppName = "Myplugin";

            Autodesk.AutoCAD.Runtime.RegistryKey regAcadProdKey = Autodesk.AutoCAD.Runtime.Registry.CurrentUser.OpenSubKey(sProdKey);
            Autodesk.AutoCAD.Runtime.RegistryKey regAcadAppKey = regAcadProdKey.OpenSubKey("Applications", true);

            // 检查“MyApp”键是否存在   Check to see if the "MyApp" key exists
            //string[] subKeys = regAcadAppKey.GetSubKeyNames();
            //foreach (string subKey in subKeys)
            //{
            //    // 如果已经存在就退出  If the application is already registered, exit
            //    if (subKey.Equals(sAppName))
            //    {
            //        regAcadAppKey.Close();
            //        return;
            //    }
            //}

            // 获得模块的位置   Get the location of this module
            string sAssemblyPath = Assembly.GetExecutingAssembly().Location;

            // 注册应用程序  Register the application
            Autodesk.AutoCAD.Runtime.RegistryKey regAppAddInKey = regAcadAppKey.CreateSubKey(sAppName);
            regAppAddInKey.SetValue("DESCRIPTION", sAppName, RegistryValueKind.String);
            regAppAddInKey.SetValue("LOADCTRLS", 14, RegistryValueKind.DWord);
            regAppAddInKey.SetValue("LOADER", sAssemblyPath, RegistryValueKind.String);
            regAppAddInKey.SetValue("MANAGED", 1, RegistryValueKind.DWord);

            regAcadAppKey.Close();
        }
        static public void UnregisterMyApp()
        {
            // 获得 AutoCAD 应用程序注册表键Get the AutoCAD Applications key
            string sProdKey = HostApplicationServices.Current.UserRegistryProductRootKey;
            string sAppName = "Myplugin";

            Autodesk.AutoCAD.Runtime.RegistryKey regAcadProdKey = Autodesk.AutoCAD.Runtime.Registry.CurrentUser.OpenSubKey(sProdKey);
            Autodesk.AutoCAD.Runtime.RegistryKey regAcadAppKey = regAcadProdKey.OpenSubKey("Applications", true);

            // 删除应用程序键  Delete the key for the application
            regAcadAppKey.DeleteSubKeyTree(sAppName);
            regAcadAppKey.Close();
        }
    }


}
