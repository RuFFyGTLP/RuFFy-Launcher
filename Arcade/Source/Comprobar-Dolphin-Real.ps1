[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Dolphin,
    [string]$Executable = (Join-Path $PSScriptRoot '..\RuFFy Arcade.exe')
)
$ErrorActionPreference = 'Stop'
$dolphinPath = (Resolve-Path -LiteralPath $Dolphin).ProviderPath
$launcherPath = (Resolve-Path -LiteralPath $Executable).ProviderPath
if ([IO.Path]::GetFileName($dolphinPath) -ne 'Dolphin.exe') {
    throw 'La prueba requiere un ejecutable Dolphin.exe instalado.'
}
if ($PSVersionTable.PSEdition -eq 'Core') {
    $shell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
    & $shell -NoLogo -NoProfile -File $PSCommandPath -Dolphin $dolphinPath -Executable $launcherPath
    exit $LASTEXITCODE
}

$root = Join-Path $env:TEMP ('RuFFy-Dolphin-Real-' + [Guid]::NewGuid().ToString('N'))
$engine = Split-Path -Parent $dolphinPath
$copy = Join-Path $root 'Games\Motor'
$null=New-Item -ItemType Directory -Path $copy -Force
Write-Host $root
foreach($name in 'Dolphin.exe','qt.conf','Qt6Core.dll','Qt6Gui.dll','Qt6Svg.dll','Qt6Widgets.dll','QtPlugins','Sys','Languages'){
 Copy-Item -LiteralPath (Join-Path $Engine $name) -Destination $copy -Recurse
}
[IO.File]::WriteAllText((Join-Path $copy 'portable.txt'),'')
[IO.File]::WriteAllText((Join-Path $root 'Arcade-portatil.json'),'{"Version":1,"PreviousRoot":"C:\\RuFFy-Dolphin-Prueba"}')
# El proceso se crea en otro escritorio. No se llama a SwitchDesktop.
Add-Type -TypeDefinition @"
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
public static class IsolatedDolphin
{
 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
 struct Startup
 {
  public int Size;
  public string Reserved, Desktop, Title;
  public int X,Y,Width,Height,CharsX,CharsY,Fill,Flags;
  public short Show, ReservedSize;
  public IntPtr ReservedBytes,Input,Output,Error;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct Child { public IntPtr Process,Thread; public int ProcessId,ThreadId; }
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
 [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool CreateProcess(string application,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string cwd,ref Startup startup,out Child process);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint timeout);
 [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
 [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr handle,out uint code);
 public static void Run(string executable,string args,string cwd)
 {
  string name="RuFFy-Dolphin-"+Guid.NewGuid().ToString("N");
  IntPtr desktop=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x000F01FF,IntPtr.Zero);
  if(desktop==IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
  try
  {
   var info=new Startup {Size=Marshal.SizeOf(typeof(Startup)),Desktop=name};
   var command=new StringBuilder("\""+executable+"\" "+args);
   Child child;
   if(!CreateProcess(executable,command,IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,cwd,ref info,out child))
    throw new Win32Exception(Marshal.GetLastWin32Error());
   try
   {
    if(WaitForSingleObject(child.Process,12000)!=0)
    {
     TerminateProcess(child.Process,1);
     WaitForSingleObject(child.Process,5000);
     throw new TimeoutException("Dolphin no finalizó el programa propio.");
    }
    uint code;
    if(!GetExitCodeProcess(child.Process,out code)||code!=0) throw new InvalidOperationException("Salida de Dolphin: "+code);
   }
   finally {CloseHandle(child.Thread);CloseHandle(child.Process);}
  }
  finally {CloseDesktop(desktop);}
 }
}
"@
$assembly=[Reflection.Assembly]::LoadFile($launcherPath)
$program=$assembly.GetType('Program',$true)
$private=[Reflection.BindingFlags]'Static,NonPublic'
$program.GetField('Home',$private).SetValue($null,[string]$root)
$planMethod=$program.GetMethod('Plan',$private)
$setProfile=$program.GetMethod('SetGameSaveProfile',$private)
$motorExe=Join-Path $copy 'Dolphin.exe'
if ((Get-FileHash -LiteralPath $motorExe).Hash -ne (Get-FileHash -LiteralPath $dolphinPath).Hash) {
    throw 'El binario de prueba difiere del Dolphin instalado.'
}
$previousWrites=@()
foreach($slot in 'azul','verde'){
 $id='dolphin-prueba-'+$slot
 $dol=Join-Path $root ($id+'.dol')
 $bytes=[byte[]]::new(288)
 # Cabecera DOL mínima y cuatro instrucciones PowerPC propias. El salto final
 # llama al punto de salida para homebrew de Dolphin.
 $words=@{0='100';72='80003100';144='20';224='80003100';256='3C608000';260='60631800';264='7C6903A6';268='4E800420'}
 foreach($offset in $words.Keys){
  $word=[BitConverter]::GetBytes([Convert]::ToUInt32($words[$offset],16))
  [Array]::Reverse($word); [Array]::Copy($word,0,$bytes,$offset,4)
 }
 [IO.File]::WriteAllBytes($dol,$bytes)
 $profile=Join-Path $root ('Perfil-'+$slot)
 $config=Join-Path $profile 'Config'
 $null=New-Item -ItemType Directory -Path $config -Force
 [IO.File]::WriteAllLines((Join-Path $config 'Logger.ini'),[string[]]@('[Options]','WriteToFile = True','Verbosity = 4','[Logs]','BOOT = True','MASTER = True'))
 [IO.File]::WriteAllLines((Join-Path $config 'Dolphin.ini'),[string[]]@('[Analytics]','PermissionAsked = True','Enabled = False','[AutoUpdate]','UpdateTrack =','[Interface]','ConfirmStop = False','[DSP]','Backend = No Audio Output'))
 $entry=[Activator]::CreateInstance($assembly.GetType('Entry',$true),$true)
 $entry.id=$id
 $entry.title=$id
 $entry.system='Dolphin'
 $entry.exe=$motorExe
 $entry.required=[string[]]@($dol)
 $entry.args=[string[]]@('--batch','--exec',$dol,'--video_backend','Null','--')
 $null=$setProfile.Invoke($null,[object[]]@($entry.PSObject.BaseObject,$true,[string]$profile))
 $plan=$planMethod.Invoke($null,@($entry.PSObject.BaseObject))
 [IsolatedDolphin]::Run($plan.FileName,$plan.Arguments,$plan.WorkingDirectory)
 $log=Join-Path $profile 'Logs\dolphin.log'
 if(!(Test-Path -LiteralPath $log) -or !(Get-Content -LiteralPath $log -Raw).Contains($id)){throw 'El perfil no registró el escenario previsto'}
 $sram = Join-Path $profile 'GC\SRAM.raw'
 if (!(Test-Path -LiteralPath $sram -PathType Leaf) -or (Get-Item -LiteralPath $sram).Length -le 0) {
     throw 'El arranque no guardó la SRAM en el perfil.'
 }
 foreach ($write in $previousWrites) {
     if ((Get-FileHash -LiteralPath $write.Path).Hash -ne $write.Hash) { throw 'Cambió el perfil anterior.' }
 }
 $previousWrites = @(Get-ChildItem -LiteralPath $profile -File -Recurse | Get-FileHash)
 Write-Output "Dolphin inició y cerró $slot con registro, configuración y SRAM en su carpeta."
}

if (Test-Path -LiteralPath (Join-Path $copy 'User\GC\SRAM.raw')) {
    throw 'El motor escribió la SRAM de la prueba fuera del perfil elegido.'
}