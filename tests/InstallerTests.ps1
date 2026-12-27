param(
    [string]$Setup,
    [string]$TestRoot=(Join-Path $PSScriptRoot ('..\work\installer-check-'+[guid]::NewGuid().ToString('N').Substring(0,8))),
    [string]$Makensis=$env:QSL_MAKENSIS
)
$ErrorActionPreference='Stop'
if(!$Makensis){
    $Makensis=Join-Path $PSScriptRoot '..\work\nsis\makensis.exe'
    if(!(Test-Path -LiteralPath $Makensis)){
        $Makensis=(Get-Command makensis.exe -ErrorAction Stop).Source
    }
}
$workspace=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$testPath=[IO.Path]::GetFullPath($TestRoot)
if(!$testPath.StartsWith($workspace+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or
    (Test-Path -LiteralPath $testPath)){throw 'Choose a new test directory inside this workspace.'}
if(!$Setup){$Setup=Join-Path $workspace 'outputs\2.0.1\QSLPost-Setup-2.0.1.exe'}
$published=Get-Item -LiteralPath $Setup
$payload=Join-Path $workspace 'build\release'
$releaseApp=Join-Path $payload 'QslPost.exe'
$releaseVersion=(Get-Item -LiteralPath $releaseApp).VersionInfo.ProductVersion
$testKey='QslPost.InstallTest.'+[guid]::NewGuid().ToString('N')
$regPath='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\'+$testKey
$installPath=Join-Path $testPath 'installed'
$profilePath=Join-Path $testPath 'profile'
$defaultData=Join-Path $profilePath 'Data'
$customData=Join-Path $testPath 'custom-data'
$customCache=Join-Path $testPath 'custom-cache'
$manualBackup=Join-Path $testPath 'manual-backup.xml'
$exe=Join-Path $installPath 'QslPost.exe'
$uninstall=Join-Path $installPath 'Uninstall.exe'
$shortcut=Join-Path $testPath 'QSL 邮务台.lnk'
$menu=Join-Path $testPath 'StartMenu\QSL 邮务台.lnk'
$fixture=Join-Path $testPath 'setup-fixture.exe'
$checks=[Collections.Generic.List[string]]::new()

function Check-Qsl([bool]$ok,[string]$message){
    if(!$ok){throw $message}
    $checks.Add($message)
    Write-Output ('PASS '+$message)
}
function Run-QslSetup([string]$program){
    $process=Start-Process -FilePath $program -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
    if($process.ExitCode -ne 0){throw ('Installer returned '+$process.ExitCode+' for '+$program)}
}
function Seed-QslProfile([switch]$Custom){
    $arguments=@('seed',$profilePath,$manualBackup)
    if($Custom){$arguments+=@($customData,$customCache)}
    & $probe @arguments
    if($LASTEXITCODE){throw 'Could not seed the test profile.'}
}

Check-Qsl ($published.VersionInfo.ProductVersion -eq $releaseVersion) 'published installer and application versions match'
$image=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($published.FullName))
Check-Qsl ($image -match '<requestedExecutionLevel\s+level="requireAdministrator"') 'published setup requests administrator privileges'
New-Item -ItemType Directory -Path $testPath | Out-Null
$icon=Join-Path $workspace 'src\QslPost.ico'
& $Makensis /V2 /WX /INPUTCHARSET UTF8 ("/DPAYLOAD="+$payload) ("/DOUTPUT="+$fixture) ("/DICON="+$icon) `
    ("/DTEST_ROOT="+$testPath) ("/DTEST_ID="+$testKey) (Join-Path $workspace 'installer\QslPost.nsi')
if($LASTEXITCODE){throw 'Isolated installer build failed.'}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$probe=Join-Path $testPath 'UninstallDataProbe.exe'
Copy-Item -LiteralPath $releaseApp -Destination $testPath
& $compiler /nologo /platform:x86 /codepage:65001 ('/out:'+$probe) ('/r:'+$releaseApp) (Join-Path $PSScriptRoot 'UninstallDataProbe.cs')
if($LASTEXITCODE){throw 'Installer probe compilation failed.'}

try {
    Run-QslSetup $fixture
    Check-Qsl ((Get-FileHash -LiteralPath $exe).Hash -eq (Get-FileHash -LiteralPath $releaseApp).Hash) 'isolated installation matches the release application'
    Check-Qsl ((Get-ItemProperty -LiteralPath $regPath).InstallLocation -eq $installPath) 'uninstall registration points to the isolated directory'
    $shell=New-Object -ComObject WScript.Shell
    Check-Qsl ((Test-Path -LiteralPath $menu) -and (Test-Path -LiteralPath $shortcut) -and
        $shell.CreateShortcut($shortcut).TargetPath -eq $exe) 'normal shortcuts are created inside the test directory'
    Seed-QslProfile
    $defaultDatabase=Join-Path $defaultData 'qsl-post.xml'
    $defaultHash=(Get-FileHash -LiteralPath $defaultDatabase).Hash
    $marker=Join-Path $installPath '使用说明.txt'
    Set-Content -LiteralPath $marker -Value 'Previous release'
    $original=(Get-FileHash -LiteralPath $marker).Hash
    foreach($target in @($exe,(Join-Path $installPath 'tracking\WebView2Loader.dll'))){
        $lock=[IO.File]::Open($target,'Open','Read','None')
        try {
            $blocked=Start-Process -FilePath $fixture -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
            Check-Qsl ($blocked.ExitCode -eq 32 -and (Get-FileHash -LiteralPath $marker).Hash -eq $original) "upgrade stops before writing on exclusive lock of $target"
            $blocked=Start-Process -FilePath $uninstall -ArgumentList ("/S _?="+$installPath) -WindowStyle Hidden -Wait -PassThru
            Check-Qsl ($blocked.ExitCode -eq 32 -and (Test-Path -LiteralPath $exe) -and (Test-Path -LiteralPath $regPath)) "uninstall blocked on lock of $target"
        } finally {
            $lock.Dispose()
        }
    }
    $savedAcl=Get-Acl -LiteralPath $installPath
    $restricted=Get-Acl -LiteralPath $installPath
    $deny=[Security.AccessControl.FileSystemAccessRule]::new(
        [Security.Principal.WindowsIdentity]::GetCurrent().User,'CreateFiles','Deny')
    $restricted.AddAccessRule($deny)
    try {
        Set-Acl -LiteralPath $installPath -AclObject $restricted
        $blocked=Start-Process -FilePath $fixture -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
        Check-Qsl ($blocked.ExitCode -eq 5 -and (Get-FileHash -LiteralPath $marker).Hash -eq $original) 'directory denying file creation blocks upgrade before replacement'
    } finally {
        Set-Acl -LiteralPath $installPath -AclObject $savedAcl
    }
    try {
        (Get-Item -LiteralPath $exe).IsReadOnly=$true
        $blocked=Start-Process -FilePath $fixture -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
        Check-Qsl ($blocked.ExitCode -eq 5 -and (Get-FileHash -LiteralPath $marker).Hash -eq $original) 'read-only legacy exe blocks upgrade with permission guidance'
    } finally {
        (Get-Item -LiteralPath $exe).IsReadOnly=$false
    }
    Run-QslSetup $fixture
    Check-Qsl ((Get-FileHash -LiteralPath $defaultDatabase).Hash -eq $defaultHash) 'installing over an existing version keeps the ledger'

    Seed-QslProfile -Custom
    $customDatabase=Join-Path $customData 'qsl-post.xml'
    $customHash=(Get-FileHash -LiteralPath $customDatabase).Hash
    $manualHash=(Get-FileHash -LiteralPath $manualBackup).Hash
    $fileToKeep=Join-Path $customData 'unrelated.txt'
    $cacheFileToKeep=Join-Path $customCache 'unrelated.txt'
    Set-Content -LiteralPath $fileToKeep -Value 'Unrelated document.'
    Set-Content -LiteralPath $cacheFileToKeep -Value 'Unrelated document.'
    Set-Content -LiteralPath (Join-Path $customData '17track-token.dat') -Value 'Legacy test token.'
    $demoPath=Join-Path $profilePath 'Demo'
    New-Item -ItemType Directory -Path $demoPath | Out-Null
    Copy-Item -LiteralPath $customDatabase -Destination (Join-Path $demoPath 'qsl-post.xml')

    $cleaner=Join-Path $payload 'QslPost.DataCleanup.exe'
    $cleanupArgument='"'+$profilePath+'"'
    $lease=[IO.File]::Open((Join-Path $profilePath 'locations.lock'),'Open','ReadWrite','None')
    try {
        $child=Start-Process -FilePath $cleaner -ArgumentList $cleanupArgument -WindowStyle Hidden -Wait -PassThru
        Check-Qsl ($child.ExitCode -ne 0 -and (Get-FileHash -LiteralPath $customDatabase).Hash -eq $customHash) 'cleanup refuses a running profile before deleting records'
    } finally {$lease.Dispose()}

    $linkedFolder=Join-Path $testPath 'linked-folder'
    $demoCache=Join-Path $profilePath 'Demo.cache'
    New-Item -ItemType Directory -Path $linkedFolder,$demoCache | Out-Null
    $protectedFile=Join-Path $linkedFolder 'keep.txt'
    Set-Content -LiteralPath $protectedFile -Value 'File behind a directory junction.'
    $junction=Join-Path $demoCache '17track'
    New-Item -ItemType Junction -Path $junction -Target $linkedFolder | Out-Null
    try {
        $child=Start-Process -FilePath $cleaner -ArgumentList $cleanupArgument -WindowStyle Hidden -Wait -PassThru
        Check-Qsl ($child.ExitCode -ne 0 -and (Test-Path -LiteralPath $protectedFile) -and
            (Get-FileHash -LiteralPath $customDatabase).Hash -eq $customHash) 'cleanup stops before deleting records when a configured cache contains a junction'
    } finally {[IO.Directory]::Delete($junction)}

    $prefs=Join-Path $customData 'print-prefs.xml'
    Check-Qsl (Test-Path -LiteralPath $prefs) 'migrated profile includes the real print preferences'
    $preserved=@{}
    $backups=Get-ChildItem -LiteralPath (Join-Path $customData 'backups') -Filter '*.xml'
    foreach($path in (@($defaultDatabase,$customDatabase,$prefs)+@($backups.FullName))){
        $preserved[$path]=(Get-FileHash -LiteralPath $path).Hash
    }
    Run-QslSetup $uninstall
    foreach($path in $preserved.Keys){
        if((Get-FileHash -LiteralPath $path).Hash -ne $preserved[$path]){throw 'Silent uninstall changed user data'}
    }
    Check-Qsl (Test-Path -LiteralPath (Join-Path $customCache '17track')) 'silent uninstall preserves ledgers, preferences, backups and cache'
    Check-Qsl (!(Test-Path -LiteralPath $exe) -and !(Test-Path -LiteralPath $regPath) -and
        !(Test-Path -LiteralPath $shortcut) -and !(Test-Path -LiteralPath $menu)) 'uninstall removes the program, registration and shortcuts'
    $child=Start-Process -FilePath $cleaner -ArgumentList $cleanupArgument -WindowStyle Hidden -Wait -PassThru
    Check-Qsl ($child.ExitCode -eq 0 -and !(Test-Path -LiteralPath $prefs)) 'explicit cleanup removes print preferences'
    Check-Qsl (!(Test-Path -LiteralPath $profilePath) -and !(Test-Path -LiteralPath $customDatabase) -and
        !(Test-Path -LiteralPath ($customDatabase+'.bak')) -and !(Test-Path -LiteralPath (Join-Path $customData 'backups')) -and
        !(Test-Path -LiteralPath (Join-Path $customData '17track-token.dat')) -and
        !(Test-Path -LiteralPath (Join-Path $customCache '17track'))) 'explicit cleanup clears default, custom and demo records, automatic backups, settings and cache'
    Check-Qsl ((Test-Path -LiteralPath $fileToKeep) -and (Test-Path -LiteralPath $cacheFileToKeep) -and
        (Get-FileHash -LiteralPath $manualBackup).Hash -eq $manualHash) 'uninstall preserves unrelated files and an independently saved backup'

    Run-QslSetup $fixture
    & $probe 'empty' $profilePath
    Check-Qsl ($LASTEXITCODE -eq 0) 'reinstall after uninstall opens an empty workspace with default settings'
    Run-QslSetup $uninstall
    Check-Qsl (Test-Path -LiteralPath $profilePath) 'silent uninstall preserves a default-only profile'
} finally {
    if(Test-Path -LiteralPath $uninstall){Run-QslSetup $uninstall}
}

$checks | Set-Content -LiteralPath (Join-Path $testPath 'installer-results.txt') -Encoding utf8
Write-Output ($checks.Count.ToString()+' installer checks passed. '+$testPath)
