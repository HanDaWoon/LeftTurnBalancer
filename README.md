# Left Turn Balancer

A Cities: Skylines II code mod that balances private cars and delivery trucks across eligible left-turn lanes. It prefers a dedicated left-turn lane when both a dedicated lane and a shared through/left lane connect to the route. It uses the shared lane as more cars queue for the dedicated lane. Vehicle restrictions, lane connections, reservations, and traffic signals are respected.

Enable **Balance left-turn traffic** in the game's **Left Turn Balancer** options. The option is off by default. Version **1.2.0** supports PC game build **1.7.0f1**. The options are available in English, Korean, Japanese, and Simplified Chinese.

## Build and verify

Run these commands in PowerShell 7 from the repository root. Pass `-GamePath` to each script for a custom Steam library.

```powershell
./build.ps1
./verify-offline.ps1
./verify-installation.ps1
```

For a local test, close the game and copy `dist/LeftTurnBalancer` into the game's user-data `Mods` folder. The mod uses the installed game's assemblies at build time.

## 한국어

승용차와 배송 차량의 좌회전을 전용 차로와 직좌 차로에 분산합니다. 두 차로가 모두 다음 경로로 연결되면 전용 차로를 먼저 사용하고, 전용 차로에 차량이 몰리면 직좌 차로도 이용합니다. 게임 옵션의 **좌회전 차로 분산**에서 기능을 켤 수 있습니다. 기본값은 꺼짐입니다.
