; Exercise the same guard as the installer with synthetic inputs. No registry writes.
Unicode true
RequestExecutionLevel user
SilentInstall silent
OutFile "..\..\..\target\p01-package\platform-test.exe"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "..\..\..\desktop\src-tauri\package-hooks.nsh"

Section
  ${GetParameters} $0
  ${If} $0 == "host"
    !insertmacro NSIS_HOOK_PREINSTALL
  ${ElseIf} $0 == "minimum"
    !insertmacro RequireProbePlatform 17763 34404 "159.0.0.1"
  ${ElseIf} $0 == "old"
    !insertmacro RequireProbePlatform 17762 34404 "159.0.0.1"
  ${ElseIf} $0 == "x86"
    !insertmacro RequireProbePlatform 26300 332 "159.0.0.1"
  ${ElseIf} $0 == "arm64"
    !insertmacro RequireProbePlatform 26300 43620 "159.0.0.1"
  ${ElseIf} $0 == "missing"
    !insertmacro RequireProbePlatform 26300 34404 ""
  ${ElseIf} $0 == "empty-version"
    !insertmacro RequireProbePlatform 26300 34404 "0.0.0.0"
  ${Else}
    SetErrorLevel 99
    Quit
  ${EndIf}
  SetErrorLevel 0
SectionEnd
