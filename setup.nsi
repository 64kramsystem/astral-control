Unicode true
RequestExecutionLevel admin
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WordFunc.nsh"

!define NAME "Astral Control"
!define VERSION "0.1.4"
!define UNINSTALL "Software\Microsoft\Windows\CurrentVersion\Uninstall\AstralControl"
Name "${NAME}"
OutFile "bin\AstralControl-Setup.exe"
Icon "AstralControl.ico"
UninstallIcon "AstralControl.ico"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${NAME}"
VIAddVersionKey "FileDescription" "${NAME} Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Astral Control contributors"

!define MUI_ICON "AstralControl.ico"
!define MUI_UNICON "AstralControl.ico"
!define MUI_COMPONENTSPAGE_NODESC
!define MUI_FINISHPAGE_RUN "$INSTDIR\AstralControl.exe"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro Init
    ${IfNot} ${RunningX64}
        MessageBox MB_OK|MB_ICONSTOP "Astral Control requires 64-bit Windows." /SD IDOK
        Abort
    ${EndIf}
    ; Only launch elevated code from the fixed, protected installation directory.
    StrCpy $INSTDIR "$PROGRAMFILES64\${NAME}"
    SetRegView 64
    SetShellVarContext all
    ; Let the app restore automatic cooling on exit. Never kill its process.
    checkRunning:
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\AstralControl") p.r0'
    ${If} $0 != 0
        System::Call 'kernel32::CloseHandle(p r0)'
        MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Choose Exit from the Astral Control tray menu, then click Retry." /SD IDCANCEL IDRETRY checkRunning
        Abort
    ${EndIf}
!macroend

Function .onInit
    !insertmacro Init
FunctionEnd

Function un.onInit
    !insertmacro Init
FunctionEnd

!macro RemoveTask
    nsExec::Exec '"$SYSDIR\schtasks.exe" /Query /TN "${NAME}"'
    Pop $0
    ${If} $0 == 0
        nsExec::Exec '"$SYSDIR\schtasks.exe" /Delete /TN "${NAME}" /F'
        Pop $0
        ${If} $0 != 0
            Abort "Could not remove the Astral Control sign-in task."
        ${EndIf}
    ${EndIf}
!macroend

Section "Astral Control and 5090 450W.xml" App
    SectionIn RO
    SetOutPath "$INSTDIR"
    File "bin\Release\net48\AstralControl.exe"
    File "bin\Release\net48\5090 450W.xml"
    File "bin\Release\net48\LICENSE.txt"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\${NAME}.lnk" "$INSTDIR\AstralControl.exe"
    WriteRegStr HKLM "${UNINSTALL}" "DisplayName" "${NAME}"
    WriteRegStr HKLM "${UNINSTALL}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKLM "${UNINSTALL}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKLM "${UNINSTALL}" "DisplayIcon" "$INSTDIR\AstralControl.exe"
    WriteRegStr HKLM "${UNINSTALL}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKLM "${UNINSTALL}" "NoModify" 1
    WriteRegDWORD HKLM "${UNINSTALL}" "NoRepair" 1
SectionEnd

Section "Start in the tray when I sign in" Startup
    ; Use the installing account's SID for both the trigger and the interactive session.
    nsExec::ExecToStack '"$SYSDIR\whoami.exe" /user /fo csv /nh'
    Pop $0
    Pop $1
    StrCmp $0 0 0 failed
    ${WordFind} $1 '"' '+3' $2
    StrCpy $3 $2 4
    StrCmp $3 "S-1-" 0 failed
    InitPluginsDir
    FileOpen $0 "$PLUGINSDIR\startup.xml" w
    FileWriteUTF16LE /BOM $0 '<?xml version="1.0" encoding="UTF-16"?>'
    FileWriteUTF16LE $0 '<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">'
    FileWriteUTF16LE $0 '<Triggers><LogonTrigger><UserId>$2</UserId></LogonTrigger></Triggers>'
    FileWriteUTF16LE $0 '<Principals><Principal id="User"><UserId>$2</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>'
    ; Never let the scheduler terminate the fan controller after its default 72 hours.
    FileWriteUTF16LE $0 '<Settings><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>'
    FileWriteUTF16LE $0 '<Actions Context="User"><Exec><Command>$INSTDIR\AstralControl.exe</Command><Arguments>--tray</Arguments></Exec></Actions></Task>'
    FileClose $0
    nsExec::ExecToLog '"$SYSDIR\schtasks.exe" /Create /TN "${NAME}" /XML "$PLUGINSDIR\startup.xml" /F'
    Pop $0
    StrCmp $0 0 done
    failed:
    MessageBox MB_OK|MB_ICONSTOP "The app was installed, but automatic startup failed. Check Task Scheduler and rerun setup." /SD IDOK
    Abort "Automatic startup failed."
    done:
SectionEnd

Section -Finish
    ${IfNot} ${SectionIsSelected} ${Startup}
        !insertmacro RemoveTask
    ${EndIf}
SectionEnd

Section "Uninstall"
    !insertmacro RemoveTask
    Delete "$SMPROGRAMS\${NAME}.lnk"
    Delete "$INSTDIR\5090 450W.xml"
    Delete "$INSTDIR\LICENSE.txt"
    Delete "$INSTDIR\AstralControl.exe"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKLM "${UNINSTALL}"
SectionEnd
