using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

// The declarations below preserve COM method order. Only called methods need parameters.
[ComImport,Guid("c37ea93a-e7aa-450d-b16f-9746cb0407f3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
 void Commit(); void WaitForCommitCompletion(); void GetFrameStatistics();
 void CreateTargetForHwnd(IntPtr window,bool top,out ITarget target);
 void CreateVisual(out IVisual visual);
 void CreateSurface(); void CreateVirtualSurface(); void CreateSurfaceFromHandle();
 void CreateSurfaceFromHwnd(IntPtr window,out IntPtr surface);
}
[ComImport,Guid("eacdd04c-117e-4e17-88f4-d1b12b0e3d89"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ITarget {void SetRoot(IVisual root);}
[ComImport,Guid("4d93059d-097b-4651-9a60-f0f25116e2f3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVisual {
 void X();void AnimateX();void Y();void AnimateY();void Matrix();void Transform();
 void TransformParent();void Effect();void Interpolation();void Border();void Rect();void Clip();
 void SetContent(IntPtr surface);
}
sealed class Composition:IDisposable{
 [DllImport("dcomp.dll",PreserveSig=false)]static extern void DCompositionCreateDevice(IntPtr dxgi,ref Guid iid,out IDevice device);
 [DllImport("dwmapi.dll",PreserveSig=false)]static extern void DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr hwnd,int command);
 IDevice device;ITarget target;IVisual visual;HwndSource source;
 public Composition(IntPtr destination,Player player,System.Drawing.Rectangle area){
 try{
 // Keep the original layered surface in the compositor without displaying a second window.
 var opt=new HwndSourceParameters("Drift scene",area.Width,area.Height){
 WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x080000A0,
 UsesPerPixelTransparency=true,PositionX=area.X,PositionY=area.Y};
 source=new HwndSource(opt);
 int cloak=1;DwmSetWindowAttribute(source.Handle,13,ref cloak,4);
 source.RootVisual=player;ShowWindow(source.Handle,4);
 Guid iid=typeof(IDevice).GUID;
 DCompositionCreateDevice(IntPtr.Zero,ref iid,out device);
 device.CreateTargetForHwnd(destination,true,out target);
 device.CreateVisual(out visual);
 IntPtr surface;
 device.CreateSurfaceFromHwnd(source.Handle,out surface);
 try{visual.SetContent(surface);}finally{Marshal.Release(surface);}
 target.SetRoot(visual);device.Commit();device.WaitForCommitCompletion();
 }catch{Dispose();throw;}
 }
 public void Dispose(){
 if(visual!=null)Marshal.ReleaseComObject(visual);
 if(target!=null)Marshal.ReleaseComObject(target);
 if(device!=null)Marshal.ReleaseComObject(device);
 if(source!=null)source.Dispose();
 }
}
