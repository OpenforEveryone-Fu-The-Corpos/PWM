; ============================================================================
; A Project by Studio DLLusion (https://www.dllusion.com)
; Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
;
; Created for the free community, against corporate exploitation.
; Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
; and the official YouTube channel link must remain intact and unaltered
; in all copies and derivative works.
; ============================================================================

; NSIS installer script for PWM (per-user install, no admin required).
; Required compiler defines:
;   APP_VERSION   Semantic version (e.g. 1.0.0)
;   EXE_PATH      Absolute path to PWM.exe
;   ICON_PATH     Absolute path to src\Pwm.App\Assets\pwm.ico
;   LICENSE_PATH  Absolute path to LICENSE
;   NOTICE_PATH   Absolute path to NOTICE
;   OUT_FILE      Absolute output path for PWM-Setup.exe

!ifndef APP_VERSION | EXE_PATH | ICON_PATH | LICENSE_PATH | NOTICE_PATH | OUT_FILE
  !error "Missing required define(s): APP_VERSION, EXE_PATH, ICON_PATH, LICENSE_PATH, NOTICE_PATH, OUT_FILE"
!endif

Unicode True
SetCompressor /SOLID lzma
RequestExecutionLevel user

!define APP_NAME "PWM"
!define UNINSTALL_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PWM"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "${OUT_FILE}"
InstallDir "$LOCALAPPDATA\Programs\PWM"
InstallDirRegKey HKCU "${UNINSTALL_REG_KEY}" "InstallLocation"
BrandingText "Studio DLLusion (.keng) · www.dllusion.com"

VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "PWM Setup"
VIAddVersionKey "CompanyName" "Studio DLLusion (.keng)"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng"
VIAddVersionKey "FileDescription" "PWM – Offline Password Vault Installer"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"

!define MUI_ICON "${ICON_PATH}"
!define MUI_UNICON "${ICON_PATH}"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\PWM.exe"
!define MUI_FINISHPAGE_RUN_TEXT "$(STR_FINISH_RUN)"
!define MUI_UNCONFIRMPAGE_TEXT_TOP "$(STR_UNINST_CONFIRM)"

; Installer pages
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${LICENSE_PATH}"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

; Uninstaller pages
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

; Languages
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "German"

LangString STR_SEC_CORE ${LANG_ENGLISH} "PWM Offline Password Vault (required)"
LangString STR_SEC_CORE ${LANG_GERMAN} "PWM Offline-Passwort-Tresor (erforderlich)"

LangString STR_DESC_CORE ${LANG_ENGLISH} "Installs PWM, license notices, Start Menu shortcuts, and the Windows uninstaller."
LangString STR_DESC_CORE ${LANG_GERMAN} "Installiert PWM, Lizenzhinweise, Startmenü-Verknüpfungen und das Deinstallationsprogramm."

LangString STR_SEC_DESKTOP ${LANG_ENGLISH} "Desktop Shortcut"
LangString STR_SEC_DESKTOP ${LANG_GERMAN} "Desktop-Verknüpfung"

LangString STR_DESC_DESKTOP ${LANG_ENGLISH} "Creates a PWM shortcut on your Desktop."
LangString STR_DESC_DESKTOP ${LANG_GERMAN} "Erstellt eine PWM-Verknüpfung auf dem Desktop."

LangString STR_FINISH_RUN ${LANG_ENGLISH} "Launch PWM"
LangString STR_FINISH_RUN ${LANG_GERMAN} "PWM jetzt starten"

LangString STR_UNINST_CONFIRM ${LANG_ENGLISH} "PWM will be removed from the folder below. Your encrypted local vaults and backups in %LOCALAPPDATA%\PWM remain completely untouched."
LangString STR_UNINST_CONFIRM ${LANG_GERMAN} "PWM wird aus dem folgenden Ordner entfernt. Deine verschlüsselten Tresore und Backups in %LOCALAPPDATA%\PWM bleiben vollständig erhalten."

LangString STR_APP_RUNNING ${LANG_ENGLISH} "PWM appears to be running. Please close PWM and click Retry to continue."
LangString STR_APP_RUNNING ${LANG_GERMAN} "PWM scheint noch zu laufen. Bitte schließe PWM und klicke auf Wiederholen."

LangString STR_64BIT_REQUIRED ${LANG_ENGLISH} "PWM requires a 64-bit version of Windows 10 or Windows 11."
LangString STR_64BIT_REQUIRED ${LANG_GERMAN} "PWM benötigt eine 64-Bit-Version von Windows 10 oder Windows 11."

Function .onInit
  ${IfNot} ${RunningX64}
    ${IfNot} ${Silent}
      MessageBox MB_OK|MB_ICONSTOP "$(STR_64BIT_REQUIRED)"
    ${EndIf}
    Abort
  ${EndIf}
FunctionEnd

Function EnsureNotRunning
  IfFileExists "$INSTDIR\PWM.exe" 0 done_check
  retry_loop:
    ClearErrors
    FileOpen $0 "$INSTDIR\PWM.exe" a
    ${If} ${Errors}
      ${If} ${Silent}
        Abort
      ${EndIf}
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(STR_APP_RUNNING)" IDRETRY retry_loop
      Abort
    ${Else}
      FileClose $0
    ${EndIf}
  done_check:
FunctionEnd

Function un.EnsureNotRunning
  IfFileExists "$INSTDIR\PWM.exe" 0 done_check
  retry_loop:
    ClearErrors
    FileOpen $0 "$INSTDIR\PWM.exe" a
    ${If} ${Errors}
      ${If} ${Silent}
        Abort
      ${EndIf}
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(STR_APP_RUNNING)" IDRETRY retry_loop
      Abort
    ${Else}
      FileClose $0
    ${EndIf}
  done_check:
FunctionEnd

Section "$(STR_SEC_CORE)" SecCore
  SectionIn RO

  Call EnsureNotRunning

  SetOutPath "$INSTDIR"
  File "/oname=PWM.exe" "${EXE_PATH}"
  File "/oname=LICENSE.txt" "${LICENSE_PATH}"
  File "/oname=NOTICE.txt" "${NOTICE_PATH}"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateDirectory "$SMPROGRAMS\PWM"
  CreateShortcut "$SMPROGRAMS\PWM\PWM.lnk" "$INSTDIR\PWM.exe" "" "$INSTDIR\PWM.exe" 0
  CreateShortcut "$SMPROGRAMS\PWM\Uninstall PWM.lnk" "$INSTDIR\Uninstall.exe" "" "$INSTDIR\Uninstall.exe" 0

  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  IntFmt $0 "0x%08X" $0

  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayName" "${APP_NAME} – Offline Password Vault"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "Publisher" "Studio DLLusion (.keng)"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "URLInfoAbout" "https://www.dllusion.com"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "HelpLink" "https://github.com/OpenforEveryone-Fu-The-Corpos/PWM"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "DisplayIcon" "$INSTDIR\PWM.exe,0"
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "UninstallString" "$\"$INSTDIR\Uninstall.exe$\""
  WriteRegStr HKCU "${UNINSTALL_REG_KEY}" "QuietUninstallString" "$\"$INSTDIR\Uninstall.exe$\" /S"
  WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${UNINSTALL_REG_KEY}" "EstimatedSize" "$0"
SectionEnd

Section "$(STR_SEC_DESKTOP)" SecDesktop
  SetOutPath "$INSTDIR"
  CreateShortcut "$DESKTOP\PWM.lnk" "$INSTDIR\PWM.exe" "" "$INSTDIR\PWM.exe" 0
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecCore} "$(STR_DESC_CORE)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(STR_DESC_DESKTOP)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  Call un.EnsureNotRunning

  SetOutPath "$TEMP"

  Delete "$INSTDIR\PWM.exe"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\NOTICE.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"

  Delete "$SMPROGRAMS\PWM\PWM.lnk"
  Delete "$SMPROGRAMS\PWM\Uninstall PWM.lnk"
  RMDir "$SMPROGRAMS\PWM"

  Delete "$DESKTOP\PWM.lnk"

  DeleteRegKey HKCU "${UNINSTALL_REG_KEY}"
SectionEnd
