# 좌회전 차로 분산

[English](README.md) · [Paradox Mods](https://mods.paradoxplaza.com/mods/170620/Windows)

승용차와 배송 차량의 좌회전을 전용 차로와 직좌 차로에 분산하는 Cities: Skylines II 코드 모드입니다. 두 차로가 모두 주행 경로로 이어지면 전용 차로를 우선하고, 전용 차로에 차량이 몰리면 직좌 차로도 이용합니다. 차량 제한, 차로 연결, 차로 예약과 신호는 게임의 설정을 따릅니다.

게임 옵션의 **좌회전 차로 분산**에서 기능을 켤 수 있습니다. 기본값은 꺼짐입니다. **1.2.0**은 PC 게임 **1.7.0f1**을 지원합니다. 설정 화면은 한국어, 영어, 일본어, 중국어 간체로 제공됩니다.

## 빌드 및 검증

저장소 루트에서 PowerShell 7로 실행합니다. Steam 게임 설치 경로가 기본값과 다르면 각 스크립트에 `-GamePath`를 지정합니다.

```powershell
./build.ps1
./verify-offline.ps1
./verify-installation.ps1
```

로컬에서 테스트하려면 게임을 종료한 뒤 `dist/LeftTurnBalancer` 폴더를 게임 사용자 데이터의 `Mods` 폴더로 복사합니다. 빌드에는 설치된 게임의 DLL이 필요합니다.
