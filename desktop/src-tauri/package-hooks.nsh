!include "WinVer.nsh"
!include "x64.nsh"

; Never install, remove or update the shared runtime from a migration probe.
!define PROBE_WV_KEY "Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"

!macro RequireProbePlatform build machine runtime
  ${If} ${machine} != 34404
    MessageBox MB_ICONSTOP "Perangkat belum didukung. Gunakan Windows x64." /SD IDOK
    SetErrorLevel 71
    Quit
  ${EndIf}
  ${If} ${build} < 17763
    MessageBox MB_ICONSTOP "Versi Windows terlalu lama. Perbarui Windows lalu coba lagi." /SD IDOK
    SetErrorLevel 72
    Quit
  ${EndIf}
  ${If} "${runtime}" == ""
  ${OrIf} "${runtime}" == "0.0.0.0"
    MessageBox MB_ICONSTOP "WebView2 belum tersedia. Pasang Microsoft Edge WebView2 Runtime lalu coba lagi." /SD IDOK
    SetErrorLevel 73
    Quit
  ${EndIf}
!macroend

!macro NSIS_HOOK_PREINSTALL
  Push $0
  Push $1
  Push $2
  ${WinVerGetBuild} $0
  ${GetNativeMachineArchitecture} $1
  SetRegView 32
  ReadRegStr $2 HKLM "${PROBE_WV_KEY}" "pv"
  ${If} $2 == ""
  ${OrIf} $2 == "0.0.0.0"
    ReadRegStr $2 HKCU "${PROBE_WV_KEY}" "pv"
  ${EndIf}
  SetRegView 64
  !insertmacro RequireProbePlatform $0 $1 $2
  Pop $2
  Pop $1
  Pop $0
!macroend
