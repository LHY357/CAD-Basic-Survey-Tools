using System;

//[assembly: Autodesk.AutoCAD.Runtime.ExtensionApplication(typeof(测绘插件.Class))]

namespace 测绘插件
{
    public class Class : Autodesk.AutoCAD.Runtime.IExtensionApplication
    {
        public void Initialize()
        {
        }

        public void Terminate() { }
    }
}
