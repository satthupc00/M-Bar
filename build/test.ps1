param($Exe)
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
Add-Type @"
using System;using System.Runtime.InteropServices;using System.Threading;
public class L{
[StructLayout(LayoutKind.Sequential)]struct A{public int s,f;public uint c;public int a;}[StructLayout(LayoutKind.Sequential)]struct D{public int k;public IntPtr p;public int n;}
[DllImport("user32.dll")]static extern int SetWindowCompositionAttribute(IntPtr h,ref D d);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string n);
[DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr r,bool b);[DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int a,int b,int c,int d);
[DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int c,uint f);
[DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr h,IntPtr a,IntPtr b,uint f);
[DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
[DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int v,int n);
public static IntPtr H=FindWindow("Shell_TrayWnd",null);
public static void Acc(int s,uint c){var a=new A{s=s,f=2,c=c};var p=Marshal.AllocHGlobal(16);Marshal.StructureToPtr(a,p,false);var d=new D{k=19,p=p,n=16};SetWindowCompositionAttribute(H,ref d);Marshal.FreeHGlobal(p);}
public static void Rgn(int l,int r){SetWindowRgn(H,l<0?IntPtr.Zero:CreateRectRgn(l,0,r,40),true);}
const uint C=0x4D0000FF;
public static string[] Names={"khong lam gi","accent lai cung mau","accent mau khac","0->2 ngay","cho 150ms, 0->2","cho 150ms, 0 cho 60 ->2","FRAMECHANGED","cho 150ms FRAMECHANGED","WM 031E roi accent","RedrawWindow FRAME","SWP doi size 1px","an hien","accent 3->2","bo region, cho, dat lai","0, region, cho 60, 2"};
public static void Act(int k,int l,int r){
 if(k==13){Rgn(-1,0);Thread.Sleep(60);Rgn(l,r);return;} if(k==14){Acc(0,0);Rgn(l,r);Thread.Sleep(60);Acc(2,C);return;}
 Rgn(l,r);
 switch(k){case 1:Acc(2,C);break;case 2:Acc(2,C+0x01000000);Acc(2,C);break;case 3:Acc(0,0);Acc(2,C);break;case 4:Thread.Sleep(150);Acc(0,0);Acc(2,C);break;case 5:Thread.Sleep(150);Acc(0,0);Thread.Sleep(60);Acc(2,C);break;
 case 6:SetWindowPos(H,IntPtr.Zero,0,0,0,0,0x37);break;case 7:Thread.Sleep(150);SetWindowPos(H,IntPtr.Zero,0,0,0,0,0x37);break;case 8:SendMessage(H,0x31E,(IntPtr)1,IntPtr.Zero);Acc(2,C);break;case 9:RedrawWindow(H,IntPtr.Zero,IntPtr.Zero,0x1|0x4|0x80|0x400|0x100);break;
 case 10:SetWindowPos(H,IntPtr.Zero,0,728,1024,41,0x414);SetWindowPos(H,IntPtr.Zero,0,728,1024,40,0x414);break;case 11:SetWindowPos(H,IntPtr.Zero,0,0,0,0,0x97);SetWindowPos(H,IntPtr.Zero,0,0,0,0,0x57);break;case 12:Acc(3,C);Acc(2,C);break;}}
}
"@
New-Item -ItemType Directory -Force dist\test | Out-Null
"== goc"
$i=New-Object Drawing.Bitmap 1024,768; $g=[Drawing.Graphics]::FromImage($i)
function P($x){ $a=$i.GetPixel($x,765); $u=$i.GetPixel($x,722); [int]([math]::Abs($a.R-$u.R)+[math]::Abs($a.G-$u.G)+[math]::Abs($a.B-$u.B)) }
function S { $g.CopyFromScreen(0,0,0,0,$i.Size) }
Get-Process | ? MainWindowHandle -ne 0 | % { "cua so: $($_.ProcessName)" }
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
for($k=0;$k -lt 15;$k++){
  [L]::Rgn(-1,0); [L]::Acc(0,0); Start-Sleep -Milliseconds 250; [L]::Acc(2,0x4D0000FF); Start-Sleep -Milliseconds 400
  [L]::Act($k,200,980); Start-Sleep -Milliseconds 500; S; $a="cat200: x150=$(P 150) x1000=$(P 1000)"; $i.Save("$pwd\dist\test\$k-a.png")
  [L]::Act($k,100,1010); Start-Sleep -Milliseconds 500; S; $b="noi100: x90=$(P 90) x150=$(P 150)"; $i.Save("$pwd\dist\test\$k-b.png")
  "vung $k $([L]::Names[$k]): $a | $b"
}
"PASS"
