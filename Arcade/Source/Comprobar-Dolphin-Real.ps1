[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Dolphin,
    [string]$Executable = (Join-Path $PSScriptRoot '..\RuFFy Arcade.exe'),
    [switch]$Ajustes
)
$ErrorActionPreference = 'Stop'
$dolphinPath = (Resolve-Path -LiteralPath $Dolphin).ProviderPath
$launcherPath = (Resolve-Path -LiteralPath $Executable).ProviderPath
if ([IO.Path]::GetFileName($dolphinPath) -ne 'Dolphin.exe') {
    throw 'La prueba requiere un ejecutable Dolphin.exe instalado.'
}
if ($PSVersionTable.PSEdition -eq 'Core') {
    $shell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
    $parameters = @('-Dolphin', $dolphinPath, '-Executable', $launcherPath)
    if ($Ajustes) { $parameters += '-Ajustes' }
    & $shell -NoLogo -NoProfile -File $PSCommandPath @parameters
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
 delegate bool EnumWindow(IntPtr window,IntPtr parameter);
 [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr desktop,EnumWindow callback,IntPtr parameter);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int process);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window,StringBuilder title,int length);
 public static string Run(string executable,string args,string cwd,string backend)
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
    string proof=null;
    var titles=new System.Collections.Generic.HashSet<string>();
    var timeout=System.Diagnostics.Stopwatch.StartNew();
    while(WaitForSingleObject(child.Process,50)!=0)
    {
     if(timeout.ElapsedMilliseconds>18000)
     {
      TerminateProcess(child.Process,1);
      WaitForSingleObject(child.Process,5000);
      throw new TimeoutException("Dolphin no finalizó el programa propio.");
     }
     if(backend!=null && backend.Length!=0) EnumDesktopWindows(desktop,(window,data)=>{
      int owner; GetWindowThreadProcessId(window,out owner);
      if(owner!=child.ProcessId) return true;
      var title=new StringBuilder(512);
      GetWindowText(window,title,title.Capacity);
      if(title.Length!=0) titles.Add(title.ToString());
      if(title.ToString().Contains(" | "+backend+" | ")) proof=title.ToString();
      return true;
     },IntPtr.Zero);
    }
    uint code;
    if(!GetExitCodeProcess(child.Process,out code)||code!=0) throw new InvalidOperationException("Salida de Dolphin: "+code);
    if(!String.IsNullOrEmpty(backend) && proof==null)
     throw new InvalidOperationException("No se observó en ejecución el backend " + backend +
         ". Títulos observados: " + String.Join("; ", titles));
    return proof;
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
 # Cabecera DOL mínima. El programa de ajustes consulta el puerto 1 de GameCube,
 # espera a que se publique el backend activo, y sale mediante el punto homebrew.
 $words=@{0='100';72='80003100';144='20';224='80003100';256='3C608000';260='60631800';264='7C6903A6';268='4E800420'}
 if ($Ajustes) {
     $bytes = [byte[]]::new(320)
     $words = @{
         0='100'; 72='80003100'; 144='40'; 224='80003100'
         256='3C80CC00'; 260='3C604000'; 264='90646480'; 268='3C600003'; 272='60630801'; 276='90646434'
         280='3C601800'; 284='7C6903A6'; 288='42000000'
         292='3C608000'; 296='60631800'; 300='7C6903A6'; 304='4E800420'
     }
 }
 foreach($offset in $words.Keys){
  $word=[BitConverter]::GetBytes([Convert]::ToUInt32($words[$offset],16))
  [Array]::Reverse($word); [Array]::Copy($word,0,$bytes,$offset,4)
 }
 [IO.File]::WriteAllBytes($dol,$bytes)
 $profile=Join-Path $root ('Perfil-'+$slot)
 $config=Join-Path $profile 'Config'
 $null=New-Item -ItemType Directory -Path $config -Force
 [IO.File]::WriteAllLines((Join-Path $config 'Logger.ini'),[string[]]@('[Options]','WriteToFile = True','Verbosity = 4','[Logs]','BOOT = True','MASTER = True','SI = True'))
 [IO.File]::WriteAllLines((Join-Path $config 'Dolphin.ini'),[string[]]@('[Analytics]','PermissionAsked = True','Enabled = False','[AutoUpdate]','UpdateTrack =','[Interface]','ConfirmStop = False','[DSP]','Backend = No Audio Output'))
 $driver = if($slot -eq 'azul') {'Null'} else {'Software Renderer'}
 $pad = if($slot -eq 'azul') {'True'} else {'False'}
 [IO.File]::AppendAllLines((Join-Path $config 'Dolphin.ini'),[string[]]@('[Core]',"GFXBackend = $driver",'SIDevice0 = 6'))
 [IO.File]::WriteAllLines((Join-Path $config 'GCPadNew.ini'),[string[]]@('[GCPad1]','Device = Fixture/99/Inexistente',"Options/Always Connected = $pad"))
 $entry=[Activator]::CreateInstance($assembly.GetType('Entry',$true),$true)
 $entry.id=$id
 $entry.title=$id
 $entry.system='Dolphin'
 $entry.exe=$motorExe
 $entry.required=[string[]]@($dol)
 $entry.args=[string[]]@('--batch','--exec',$dol,'--')
 $null=$setProfile.Invoke($null,[object[]]@($entry.PSObject.BaseObject,$true,[string]$profile))
 $plan=$planMethod.Invoke($null,@($entry.PSObject.BaseObject))
 $expectedDriver = if ($Ajustes) { $driver } else { $null }
 $titleProof = [IsolatedDolphin]::Run($plan.FileName,$plan.Arguments,$plan.WorkingDirectory,$expectedDriver)
 $log=Join-Path $profile 'Logs\dolphin.log'
 if(!(Test-Path -LiteralPath $log) -or !(Get-Content -LiteralPath $log -Raw).Contains($id)){throw 'El perfil no registró el escenario previsto'}
 if ($Ajustes) {
     $answered = (Get-Content -LiteralPath $log -Raw).Contains('PAD - Direct (Request length: 3)')
     if ($answered -ne ($slot -eq 'azul')) {
         throw "El puerto de mando de $slot no respondió según el ajuste previsto."
     }
     Write-Output "Backend observado: $titleProof. Respuesta del mando emulado: $answered."
 }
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