# 사랑과 평화 1호 UI 구조 (AI 작업용)

이 문서를 읽는 AI에게: 아래 순서대로 이 UI를 게임에 적용하세요. 화면 모양은 이미 완성되어 있습니다. 새로 디자인하지 말고, 만들어진 프리팹에 게임 값과 동작만 연결하세요.

- 버전: v0.5 (2026-12-19)
- 기준 화면: 1920×1080, 높이 맞춤
- 엔진: 유니티 uGUI로 조립 스크립트를 만들었다. 유니티 2022.3.62f1에서 확인했다. 유니티 6은 확인하지 않았다
- 색, 글꼴, 문구 규칙은 같은 폴더의 `읽어주세요_AI용.md`에 있다

## 1. 작업 순서

1. 이 문서가 든 `LovePeaceUI` 폴더를 유니티 프로젝트의 `Assets` 안에 넣는다.
2. 메뉴 `Tools > 사랑과 평화 UI > 전부 만들기`를 실행한다. `LovePeaceUI/Prefabs`에 화면 프리팹 17개가 생긴다.
3. `screens/`의 그림과 프리팹을 비교해 같은지 확인한다.
4. 게임 코드를 먼저 읽고, 시간, 선체, 어망, 어창, 수온, 납품량, 날씨, 적 위치가 어느 변수에 있는지 찾는다.
5. 화면을 열고 닫는 스크립트 하나와 화면별 연결 스크립트를 `LovePeaceUI` 밖의 폴더에 만든다.
6. 3장부터 5장의 표대로 값을 연결한다.
7. 8장의 확인 목록을 하나씩 실행해 본다.

지킬 것

- `Prefabs` 안의 프리팹을 직접 고치지 않는다. 다시 만들면 덮어써진다. 컴포넌트를 붙일 때는 Prefab Variant를 만들거나 실행 중에 붙인다.
- 요소는 이름 경로로 찾는다. 예: `transform.Find("ShipStatus/Hull")`. 숨긴 요소도 이 방법으로 찾을 수 있다.
- 글자는 uGUI의 `Text`다. TextMeshPro가 아니다.
- 화면의 숫자와 이름은 모두 예시다. 시작할 때 실제 값으로 바꾼다.
- 게임에 없는 값은 지어내지 말고, 해당 요소를 끄고 사람에게 알린다.
- 씬에 `EventSystem`이 없으면 만든다.

유니티가 아니면 `layouts.json`의 위치와 `manifest.json`의 9슬라이스 값으로 같은 화면을 만든다. `web/`에 같은 화면의 HTML이 있다.

## 2. 화면 흐름

```text
01_title ──새 작전──> 13_intro(처음만) ──> 02_departure
01_title ──이어하기──> 02_departure
02_departure <──> 03_upgrade
02_departure ──출항하기──> 04_hud
04_hud ──E, 항구 근처──> 08_port ──다시 출항──> 04_hud
04_hud ──M──> 07_map        (시간 멈춤, M이나 Esc로 닫기)
04_hud ──Esc──> 15_info     (시간 멈춤, Esc로 닫기)
04_hud ──I──> 11_codex      (시간 멈춤, I나 Esc로 닫기)
15_info ──설정──> 12_pause
08_port ──목표 달성──> 09_result_success ──> 다음 계절 02_departure
04_hud ──침몰, 기한 초과──> 10_result_fail ──다시 도전──> 02_departure
```

- 열린 화면은 `04_hud` 위에 얹는다. `sortingOrder`는 HUD 0, 나머지 10으로 한다.
- 시간을 멈출 때는 `Time.timeScale = 0`을 쓴다. `Goal`과 `Toast`도 함께 멈춘다.
- 이어하기를 02_departure로 보낸 것, 조업 정보와 도감에서 시간을 멈추는 것, 다시 도전을 준비 화면부터 시작하게 한 것은 제안이다. 게임에 정해진 흐름이 있으면 그쪽을 따른다.

## 3. 항해 화면 `04_hud`

**실제 게임에서 쓰는 항해 화면은 `04_hud` 하나다.** 상태별 요소가 모두 숨긴 채 들어 있다. 아래 다섯 개는 모습을 보여 주는 예시라 게임에 넣지 않는다.

- `05_hud_net`: Space로 어망을 조준하는 모습
- `06_hud_enemy`: 적이 화면 밖에서 다가오는 모습
- `14_hud_sinking`: 선체 30 이하에서 교전하는 모습
- `16_hud_notice`: 다른 어종을 잡고 항구에 가까워진 모습
- `17_hud_goal`: 목표 어종을 잡은 모습

### 구조

표기: 이름, [종류나 그림], 부모 왼쪽 위 기준 x,y 폭x높이, 고정 위치(t 위, m 가운데, b 아래, l 왼쪽, c 가운데, r 오른쪽)

```text
DangerEdge  [danger_edge]  화면 전체  (숨김)
TimeBar  [panel_plate]  810,40 300x92  tc
  TimeIcon  [icon_time_day]  24,16 40x40
  Day  [글자 30]  76,18 96x38 "3일차"
  Clock  [글자 34]  166,15 112x42 "14:20"
  Day1 ~ Day7  [gauge_fill_orange]  24,66 32x10
ShipStatus  [panel_plate]  40,932 400x108  bl
  HullGauge  [gauge_track]  116,16 206x28
    Fill  [gauge_fill_green]  3,3 156x22
  Hull  [글자 28]  326,12 52x35 "78"
  Net1 ~ Net6  [gear_net_count]  116,57 34x34
  NetCount  [글자 28]  326,56 52x35 "3"
MiniMapGroup  [묶음]  1600,654 280x386  br
  Temperature  [sample_temperature_spring]  12,12 256x246
  Land  [map_land]  12,12 256x246
  Port  [marker_port_yeosu]  115,158 28x28
  Player  [marker_player]  128,192 34x34
  Frame  [map_frame]  0,0 280x274
  TempBar  [subtitle_bar]  0,278 280x54
    WaterTemp  [글자 28]  150,10 114x35 "16.4°C"
  Keys  [subtitle_bar]  0,338 280x48
    KeyInfo  [keycap]  26,7 58x34
      Label  [글자 18]  0,3 58x22 "Esc"
    KeyMap  [keycap]  160,7 34x34
      Label  [글자 18]  0,3 34x22 "M"
PortArrow  [port_arrow]  1330,250 72x72  mc
EnemyTag  [묶음]  1560,560 260x60  mc  (숨김)
  EnemyName  [글자 22]  0,0 260x28 "강화선"
  EnemyHp  [gauge_track]  30,30 200x20
    Fill  [gauge_fill_red]  3,3 116x14
HarpoonReticle  [reticle_harpoon]  1640,370 96x96  mc  (숨김)
EnemyArrow  [enemy_arrow]  1744,430 120x120  mr  (숨김)
NetReticle  [묶음]  180,470 480x400  mc  (숨김)
  Net  [reticle_net_ok]  0,0 480x400
Prompt  [subtitle_bar]  835,880 250x60  bc  (숨김)
  Key  [keycap]  16,12 34x34
    Label  [글자 18]  0,3 34x22 "E"
  Label  [글자 24]  62,13 172x30 "여수항에 입항"
Goal  [panel_paper]  1540,40 340x64  tr  (숨김)
  Picture  [fish_squid]  12,4 52x52
  FishName  [글자 22]  70,17 112x28 "등불오징어"
  Caught  [글자 24]  180,15 48x30 "+8"
  Progress  [글자 24]  230,15 94x30 "24 / 40"
Toast  [toast]  810,156 300x68  tc  (숨김)
  Label  [글자 26]  76,17 200x32 "볕멸치 +3마리"
```

### 값 연결

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `TimeBar/Day`, `TimeBar/Clock` | `3일차`, `14:20` |
| `TimeBar/TimeIcon` | 낮 `icon_time_day`, 밤 `icon_time_night`. 새벽과 해질녘은 `icon_time_dawn`, `icon_time_dusk` |
| `TimeBar/Day1~7` | 지난 날 `gauge_fill_orange`, 오늘 `gauge_fill_yellow`, 남은 날 `gauge_track` |
| `ShipStatus/Hull` | 선체 수치 (정수) |
| `ShipStatus/HullGauge/Fill` | 선체 / 최대 선체. 절반보다 많으면 `gauge_fill_green`, 그 아래 `gauge_fill_yellow`, 30 이하 `gauge_fill_red` |
| `ShipStatus/NetCount` | 남은 어망 수. 0이면 글자색 `#F7BE2B` |
| `ShipStatus/Net1~6` | 최대 어망 수만큼 켠다 (기본 4, 강화 6). 남은 것은 `gear_net_count` 그림에 흰색, 쓴 것은 `icon_net_empty`에 흐린 색 |
| `MiniMapGroup/Temperature` | 지금 수온으로 그린 그림. 아래 "수온 그리기" 참고 |
| `MiniMapGroup/Player` | 배 위치와 방향. 아래 "지도 좌표" 참고 |
| `MiniMapGroup/Port` | 권장 항구. 그림은 `marker_port_항구이름` |
| `MiniMapGroup/TempBar/WaterTemp` | 배가 있는 곳의 수온. `16.4°C` |
| `PortArrow` | 배에서 권장 항구 쪽. 항구가 화면에 보이면 끈다 |
| `Goal/Picture`, `Goal/FishName` | 목표 어종의 `sticker`와 이름 |
| `Goal/Caught` | 방금 잡은 수. `+8` |
| `Goal/Progress` | (납품한 수 + 어창에 실은 목표 어종 수) / 목표. `24 / 40` |
| `Toast/Icon`, `Toast/Label` | 목표가 아닌 어획과 상황 알림. `strings.json`의 icon과 text |
| `Prompt/Key/Label`, `Prompt/Label` | 입항 안내. `E`, `여수항에 입항` |
| `NetReticle` | 어망 조준 위치와 크기. 던질 수 있는 범위와 같게 |
| `NetReticle/Net` | 던질 수 있으면 `reticle_net_ok`, 없으면 `reticle_net_blocked` |
| `HarpoonReticle` | 작살 조준점. 마우스 위치 |
| `EnemyTag` | 화면 안 적 배의 바로 아래 |
| `EnemyTag/EnemyName`, `EnemyTag/EnemyHp/Fill` | 적 이름, 적 체력 비율 |
| `EnemyArrow` | 화면 밖 적이 있는 쪽 가장자리. 화살표를 적 쪽으로 돌린다 |
| `DangerEdge` | 선체 30 이하일 때 화면 전체 |

### 켜고 끄기

| 상황 | 켜는 것 | 끄는 때 |
|---|---|---|
| 항상 | `TimeBar`, `ShipStatus`, `MiniMapGroup` | 끄지 않는다 |
| 항구가 화면 밖 | `PortArrow` | 항구가 보일 때 |
| 입항할 수 있는 거리 | `Prompt` | 멀어질 때 |
| 목표 어종을 잡음 | `Goal`의 글자를 바꾸고 `Show()` | 스스로 사라진다 (2초 보이고 1초 페이드) |
| 다른 어종을 잡음, 상황 알림 | `Toast`의 글자를 바꾸고 `Show()` | 스스로 사라진다 |
| Space를 누르는 동안 | `NetReticle` | 손을 뗄 때 |
| 작살 조준 | `HarpoonReticle` | 조준하지 않을 때, 어망 조준 중 |
| 적이 다가오고 화면 밖 | `EnemyArrow` | 화면에 들어올 때, 멀어질 때 |
| 적이 화면 안에서 교전 | `EnemyTag` | 나포, 도주 |
| 선체 30 이하 | `DangerEdge` | 30을 넘을 때 |

`Goal`과 `Toast`는 오브젝트를 끄지 않는다. 붙어 있는 `LovePeaceFadeNotice`가 투명도로 숨긴다. 나머지는 `SetActive`로 켜고 끈다.

```csharp
// 목표 어종을 잡았을 때
hud.Find("Goal/Caught").GetComponent<Text>().text = "+" + caught;
hud.Find("Goal/Progress").GetComponent<Text>().text = (delivered + targetInHold) + " / " + goal;
hud.Find("Goal").GetComponent<LovePeaceFadeNotice>().Show();
```

### 하지 말 것

- 화면 가운데에 경고 글을 띄우지 않는다. 적 접근은 `EnemyArrow`, 침몰 위험은 `DangerEdge`로만 알린다.
- 무기 칸과 조작 안내를 항해 화면에 다시 넣지 않는다.
- 납품 목표를 계속 띄워 두지 않는다.
- 목표 어종 어획을 `Toast`로 한 번 더 알리지 않는다.

## 4. 공통 연결 방법

### 게이지

`Fill`은 부모 안에 3px 여백을 두고 늘어난다. 두 값을 함께 바꾼다.

```csharp
static void SetGauge(RectTransform fill, float v)
{
    v = Mathf.Clamp01(v);
    fill.anchorMax = new Vector2(v, 1);
    fill.offsetMax = new Vector2(3 - 6 * v, -3);
    fill.gameObject.SetActive(v > 0.02f);
}
```

### 그림 바꾸기

스프라이트는 실행 중에 폴더에서 바로 읽을 수 없다. 이름과 스프라이트를 담은 `ScriptableObject` 목록을 만들고 편집기 스크립트로 채운다.

| 이름 앞부분 | 폴더 |
|---|---|
| `icon_` | `assets/icon` (흰색. `Image.color`로 색을 입힌다) |
| `fish_`, `boat_`, `gear_`, `port_` | `assets/sticker` |
| 도감 미발견 어종 | `assets/unknown` |
| 그 밖의 판, 버튼, 칸, 표식 | `assets/sprite` |

`icon_`에서 `gear_`로 바꿀 때는 색을 흰색으로 되돌린다.

### 방향 화살표

`PortArrow`, `EnemyArrow`, 지도의 `Player`는 회전 0일 때 위를 본다. 화면에서 대상까지의 방향이 `d`일 때:

```csharp
arrow.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90);
```

### 지도 좌표

`manifest.json`의 `map.bounds`를 쓴다. 미니맵, 출항 준비, 큰 지도가 모두 같은 식이다.

```text
x = (경도 - lonMin) / (lonMax - lonMin)
y = (latMax - 위도) / (latMax - latMin)
```

결과는 `Land` 그림의 왼쪽 위를 0,0으로 하는 비율이다. 게임의 월드 좌표가 경위도와 다르면 두 좌표를 바꾸는 함수를 하나만 만들어 함께 쓴다.

### 수온 그리기

- `assets/map/sample_temperature_spring.png`는 견본이다. 실제 게임에서는 어군 계산에 쓰는 수온 값으로 160×154 텍스처를 그려 `Temperature`의 스프라이트로 넣는다. 게임 속 1시간마다 한 번이면 충분하다.
- 색은 `temp_ramp` 그림에서 고른다. 왼쪽 끝이 2°C, 오른쪽 끝이 30°C다.
- 미니맵의 그림과 `WaterTemp` 숫자는 같은 수온 값에서 나와야 한다.

### 버튼

버튼에는 보통, 올림, 누름, 사용 못 함 그림이 이미 들어 있다. `onClick`만 연결한다. 못 누르게 할 때는 `interactable = false`로 둔다.

## 5. 나머지 화면의 값 연결

### `01_title` 타이틀

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `Menu/Continue` | 저장이 있으면 이어하기. 없으면 `interactable = false` |
| `Menu/NewGame` | 새 작전. 처음이면 `13_intro`, 아니면 `02_departure` |
| `Menu/Codex`, `Menu/Settings`, `Menu/Quit` | `11_codex`, 설정, 게임 종료 |

### `02_departure` 출항 준비

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `Header/Title`, `Header/SeasonIcon` | `봄 작전`, `icon_season_계절` |
| `Header/Resource` | 가진 자원 |
| `Contract/FishSlot/Picture`, `Contract/FishName`, `Contract/Goal` | 목표 어종 그림, 이름, `40마리 납품` |
| `Contract/Temp`, `Contract/Hours`, `Contract/Deadline`, `Contract/Reward` | 적정 수온, 활동 시간, 마감, 계약 보상 |
| `Contract/Hint/Text_Hint` | 선장의 한마디 |
| `Contract/FishInfo` | 버튼. `11_codex`의 해당 어종 |
| `Map/Temperature`, `Map/TargetRange` | 수온 그림, 적정 수온 영역 |
| `Map/Port_yeosu`, `Map/Label_yeosu` | 항구 7곳이 같은 이름 규칙을 쓴다. 누르면 출항지로 고른다. 고른 항구의 이름표는 `chip_orange`, 나머지는 `port_label` |
| `Map/Recommended` | 적정 수온에 가장 가까운 항구 옆 |
| `PortInfo/PortName`, `PortInfo/Sea`, `PortInfo/Marker` | 고른 항구의 이름, 바다, 표식 |
| `PortInfo/Recommend` | 권장 항구를 골랐을 때만 켠다 |
| `PortInfo/Forecast1~3` | 각각 `Time`, `Icon`, `Weather` |
| `Ship/Ship`, `Ship/Hp`, `Ship/Hold` | 선체 단계 그림, 선체, 어창 크기 |
| `Ship/SlotCount`, `Ship/Slot1~3` | 장착 수. 열린 칸 `slot_selected`와 장비 그림, 잠긴 칸 `slot_empty`와 자물쇠 |
| `Ship/GearName`, `Ship/GearInfo` | 고른 장비의 이름과 효과 |
| `Ship/ChangeGear`, `Depart` | 버튼. `03_upgrade`, 출항해서 `04_hud` |

### `03_upgrade` 선체와 장비

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `Header/Resource` | 가진 자원 |
| `Hull/HullLevel`, `Hull/Ship` | 선체 단계와 그림 |
| `Hull/Level1~3` | 지금 단계 `slot_selected`, 나머지 `slot_filled` |
| `Hull/HpGauge/Fill`, `Hull/MaxHp` | 최대 체력 / 160, 최대 체력 |
| `Hull/SlotPip1~3` | 열린 칸 `hold_cell_target`, 잠긴 칸 `hold_cell_empty` |
| `Hull/NextInfo`, `Hull/UpgradeHull/Label`, `Hull/Lack` | 다음 단계 설명, 가격, 모자란 자원. 3단계면 셋 다 끈다 |
| `Hull/UpgradeHull` | 버튼. 자원이 모자라면 `interactable = false` |
| `Gears/Equipped` | `장착 1 / 2` |
| `Gears/Gear1~7` | 각각 `Picture`, `Name`, `Effect`, `Buy`. 순서는 `game_data.json`의 gear. 장착한 장비는 `slot_paper_selected`로 바꾸고 `Buy` 대신 `Chip` |
| `Gears/Gear4/Chip` | 장착 표시 견본. 다른 장비에도 복사해 쓴다 |
| `Gears/Back` | 버튼. `02_departure` |

### `07_map` 큰 지도

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `MapPanel/Map/Temperature`, `MapPanel/Map/TargetRange` | 수온 그림, 적정 수온 영역 (T로 켜고 끈다) |
| `MapPanel/Map/Player`, `MapPanel/Map/Enemy` | 배, 발견한 적의 위치 |
| `MapPanel/Map/Storm`, `MapPanel/Map/Fog` | 태풍, 해무의 위치. 없으면 끈다 |
| `MapPanel/Map/CursorTemp`, `MapPanel/Map/CursorTemp/Value` | 마우스 옆에 그 자리의 수온. 육지 위면 끈다 |
| `MapPanel/Target/FishName`, `MapPanel/Target/Temp`, `MapPanel/Target/Hours`, `MapPanel/Target/FishSlot/Picture` | 목표 어종 |
| `MapPanel/Target/Delivered` | 납품한 수 / 목표 |
| `MapPanel/Target/Delivery/Fill`, `MapPanel/Target/Delivery/Fill1` | 노랑은 납품과 어창을 더한 비율, 주황은 납품한 비율 |
| `MapPanel/Target/RangeHelp/RangeToggle` | `checkbox_on`, `checkbox_off` |
| `MapPanel/PortInfo/PortName`, `MapPanel/PortInfo/Sea`, `MapPanel/PortInfo/Marker`, `MapPanel/PortInfo/Distance` | 고른 항구와 걸리는 시간 |
| `MapPanel/PortInfo/NowIcon`, `MapPanel/PortInfo/NowWeather`, `MapPanel/PortInfo/NextIcon`, `MapPanel/PortInfo/NextWeather` | 지금 날씨, 다음 예보 |
| `MapPanel/PortInfo/Wind`, `MapPanel/PortInfo/Wave`, `MapPanel/PortInfo/Visibility` | 바람, 파고, 시정 |
| `MapPanel/Close` | 버튼. 지도를 닫는다 |

### `08_port` 입항 정산

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `Receipt/PortName`, `Receipt/Arrival` | 항구 이름, 입항 시각 |
| `Receipt/Label_Target`, `Receipt/Value_Target` | 이번에 납품한 어종과 수 |
| `Receipt/Delivered`, `Receipt/Delivery/Fill` | 누적 납품, 비율 |
| `Receipt/Label_Sale1`, `Receipt/Value_Sale1`, `Receipt/Label_Sale2`, `Receipt/Value_Sale2` | 판매한 어종과 자원. 종류가 많으면 줄을 복사하고 종이 높이를 늘린다 |
| `Receipt/Sale`, `Receipt/TotalSale` | 이번 판매 합계, 작전 중 모은 합계 |
| `Receipt/Value_NetRefill`, `Receipt/Value_Repair` | 어망 충전, 선체 수리 |
| `Receipt/Sail` | 버튼. `04_hud`로 돌아간다 |
| `CaptainLine/Line` | 선장 대사 |

### `09_result_success` 작전 성공

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `Receipt/Operation`, `Receipt/Title` | 작전 이름, 결과 |
| `Receipt/PictureSlot/Picture` | 납품한 어종 |
| `Receipt/Value_Delivered`, `Receipt/Value_Time`, `Receipt/Value_Contract`, `Receipt/Value_SaleResource` | 납품, 걸린 시간, 계약 보상, 판매 자원 |
| `Receipt/Reward` | 받은 자원 합계 |
| `Receipt/Primary` | 버튼. 다음 계절의 `02_departure` |
| `Receipt/Prepare`, `Receipt/Home` | 버튼. `02_departure`, `01_title` |
| `CaptainLine/Line` | 선장 대사 |

### `10_result_fail` 작전 실패

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `Receipt/Title` | 침몰 `침몰했습니다`, 기한 초과 `기한이 지났습니다` |
| `Receipt/PictureSlot/Picture` | 지금 선체 그림 |
| `Receipt/Value_Delivered`, `Receipt/Value_Cause`, `Receipt/Value_Time`, `Receipt/Value_SaleResource` | 납품, 실패 원인, 버틴 시간, 판매 자원의 25% |
| `Receipt/Reward` | 받은 자원 |
| `Receipt/Primary` | 버튼. 같은 작전을 `02_departure`부터 다시 |
| `Receipt/Prepare`, `Receipt/Home` | 버튼. `02_departure`, `01_title` |
| `CaptainLine/Line` | 선장 대사 |

### `11_codex` 어종 도감

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `List/Found` | `발견 10 / 18` |
| `List/Fish_squid`, `List/Fish_squid/Picture`, `List/Fish_squid/Name` | 어종 18칸이 같은 이름 규칙을 쓴다. 발견하면 `sticker`와 이름, 아니면 `unknown`과 `???`. 고른 칸은 `slot_paper_selected` |
| `Detail/FishSlot/Picture`, `Detail/Name`, `Detail/Base`, `Detail/Grade/Label` | 고른 어종의 그림, 이름, 바탕 어종, 등급 |
| `Detail/Temp`, `Detail/Hours`, `Detail/Weather`, `Detail/FirstFound`, `Detail/TotalCaught`, `Detail/panel_paper_inset/Tip` | 적정 수온, 활동 시간, 출현 날씨, 첫 발견, 누적 포획, 도움말 |
| `Detail/Close` | 버튼. 열기 전 화면 |

### `15_info` 조업 정보

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `InfoPanel/FishSlot/Picture`, `InfoPanel/FishName`, `InfoPanel/Temp`, `InfoPanel/Hours` | 목표 어종 |
| `InfoPanel/Delivered`, `InfoPanel/InHold` | 납품한 수 / 목표, `어창에 8마리 더 있음` |
| `InfoPanel/Delivery/Fill`, `InfoPanel/Delivery/Fill1` | 노랑은 납품과 어창을 더한 비율, 주황은 납품한 비율 |
| `InfoPanel/HoldCount`, `InfoPanel/Cell1~24` | 어창. 목표 어종 `hold_cell_target`, 다른 어종 `hold_cell_fish`, 빈칸 `hold_cell_empty`. 36칸이면 한 줄에 18칸씩, 칸 22px, 간격 25px로 다시 놓는다 |
| `InfoPanel/NetCount`, `InfoPanel/Net1~4` | 남은 어망. 최대 6이면 칸 폭 70px, 간격 76px로 다시 놓는다 |
| `InfoPanel/WaterTemp/Value`, `InfoPanel/Wind/Value`, `InfoPanel/Wave/Value`, `InfoPanel/Visibility/Value` | 수온, 바람, 파고, 시정 |
| `InfoPanel/Forecast1~3` | 각각 `Icon`, `Time`, `Weather` |
| `Menu/Resume`, `Menu/Info`, `Menu/Settings`, `Menu/Codex`, `Menu/Restart`, `Menu/GiveUp` | 버튼. 계속하기, 이 화면, `12_pause`, `11_codex`, 작전 다시 시작, 작전 포기. 다시 시작과 포기는 한 번 더 묻는다 |

### `12_pause` 일시정지와 설정

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `SettingsPanel/Track_sound`, `SettingsPanel/Knob_sound`, `SettingsPanel/Value_sound` | 전체 소리. 손잡이의 x는 트랙 왼쪽 끝 + 620 × 값. `music`은 배경음악, `wave`는 효과음이고 이름 규칙이 같다 |
| `SettingsPanel/Toggle_shake`, `SettingsPanel/Toggle_range`, `SettingsPanel/Toggle_subtitle` | 화면 흔들림, 적정 수온 빗금 항상 보기, 자막 크게 보기 |
| `SettingsPanel/Windowed`, `SettingsPanel/Fullscreen` | 버튼. 고른 쪽을 `button_primary`, 다른 쪽을 `button_paper`로 |
| `SettingsPanel/Reset`, `SettingsPanel/Save` | 버튼 |
| `Tab1`, `Tab2` | 소리와 화면, 조작. 조작 탭의 내용은 아직 없다 |
| `Menu/Resume`, `Menu/Info`, `Menu/Codex` | `15_info`의 메뉴와 같다 |

### `13_intro` 오프닝과 튜토리얼

| 경로 | 넣을 값, 하는 일 |
|---|---|
| `BarTop`, `BarBottom`, `Subtitle/Line`, `Subtitle/Speaker/SpeakerName`, `Skip` | 오프닝에서 쓴다. 대사는 `INTRO_SEA`, `INTRO_CAPTAIN` |
| `TutorialCard/StepCount`, `TutorialCard/StepTitle` | 지금 할 일의 번호와 제목. 첫 항해에서 쓴다 |
| `TutorialCard/Key1`, `TutorialCard/Hint1`, `TutorialCard/Key2`, `TutorialCard/Hint2` | 누를 키와 설명. 필요 없으면 끈다 |

## 6. 문구

`strings.json`에 팀이 정한 문구 28개가 있다. `component`가 띄울 곳이다.

| component | 띄울 곳 |
|---|---|
| `toast` | `04_hud`의 `Toast` |
| `goal_notice` | `04_hud`의 `Goal` |
| `enemy_arrow` | 글로 띄우지 않는다. `EnemyArrow`를 켠다 |
| `danger_edge` | 글로 띄우지 않는다. `DangerEdge`를 켠다 |
| `subtitle` | `13_intro`의 `Subtitle` |
| `receipt` | `08_port`, `09_result_success`, `10_result_fail` |
| `center_card` | 출항할 때 잠깐 보이는 안내. 전용 화면은 없다. `Toast`로 띄운다 |

`Toast`는 한 번에 하나만 보인다. 겹치면 새 것으로 바꾼다. 글이 길면 판 폭을 글자에 맞춰 최대 540px까지 늘리고, 넘으면 두 줄로 나눈다.

## 7. 움직임

| 요소 | 움직임 |
|---|---|
| `Goal`, `Toast` | 바로 나타나 2초 보이고 1초 동안 서서히 사라진다. 이미 구현되어 있다 |
| `EnemyArrow` | 0.6초 주기로 바깥쪽 8px을 오간다 |
| `DangerEdge` | 0.8초 주기로 투명도 40%와 100%를 오간다. `CanvasGroup`을 붙여 바꾼다 |
| 게이지 | 값이 바뀌면 0.25초에 따라간다 |
| 정산서 | 0.35초에 내려온다. `Stamp`는 1.6배에서 1배로 0.12초에 찍힌다 |

설정의 화면 흔들림을 끄면 흔들기와 깜빡임을 하지 않고, `DangerEdge`는 켜진 채로 둔다.

## 8. 끝나고 확인할 것

- [ ] 항해 중에 계속 보이는 것이 시간, 선체와 남은 어망, 수온 미니맵뿐이다
- [ ] 배를 움직이면 미니맵의 배와 `WaterTemp`가 함께 바뀐다
- [ ] 목표 어종을 잡으면 `Goal`이 떴다가 사라지고, 사라지는 중에 또 잡으면 다시 선명해진다
- [ ] 다른 어종을 잡으면 `Toast`만 뜬다
- [ ] 어망을 던질 때마다 `NetCount`와 그림이 줄고, 0이면 조준 그림이 `reticle_net_blocked`로 바뀐다
- [ ] 어망 추가 장비를 달면 그림이 6개가 된다
- [ ] 적이 화면 밖에 있을 때만 `EnemyArrow`가 보이고, 적 쪽을 가리킨다
- [ ] 선체가 30 이하일 때 `DangerEdge`가 켜지고, 입항해 수리하면 꺼진다
- [ ] Esc, M, I로 화면을 열면 시간이 멈추고, 닫으면 다시 흐른다
- [ ] 입항, 성공, 실패 화면의 숫자가 실제 기록과 같다
- [ ] 16:9, 4:3, 21:9에서 겹치거나 잘리는 것이 없다
- [ ] 예시 숫자와 이름이 남아 있는 곳이 없다

끝나면 연결하지 못한 값과 새로 정한 것을 목록으로 사람에게 알린다.

## 9. 화면별 구조

주요 요소만 적었다. 전체는 `layouts.json`에 있다.

### `01_title`

```text
Logo  [logo_title]  70,36 800x360  tl
Menu  [panel_plate]  160,420 400x474  tl
  Continue  [버튼]  40,36 320x72
  NewGame  [버튼]  40,122 320x72
  Codex  [버튼]  40,208 320x72
  Settings  [버튼]  40,294 320x72
  Quit  [버튼]  40,380 320x64
Team  [subtitle_bar]  160,996 330x44  bl
```

### `02_departure`

```text
Dim  [white]  화면 전체
Header  [panel_plate]  280,40 1360x84  mc
  SeasonIcon  [icon_season_spring]  28,18 44x44
  Title  [글자 38]  84,17 200x48 "봄 작전"
  Resource  [글자 36]  1190,17 136x45 "86"
Contract  [panel_paper]  280,144 420x872  mc
  FishSlot  [slot_paper]  28,64 364x200
  FishName  [글자 42]  28,280 364x52 "등불오징어"
  Goal  [글자 32]  28,338 364x40 "40마리 납품"
  Temp  [글자 28]  200,418 192x35 "12~20°C"
  Hours  [글자 28]  200,466 192x35 "밤 19~05시"
  Deadline  [글자 28]  200,514 192x35 "7일차 24시"
  Reward  [글자 28]  200,562 192x35 "60"
  Hint  [panel_paper_inset]  28,640 364x116
  FishInfo  [버튼]  28,780 364x64
Map  [묶음]  732,156 540x520  mc
  Temperature  [sample_temperature_spring]  0,0 540x520
  TargetRange  [sample_range_squid_spring]  0,0 540x520
  Land  [map_land]  0,0 540x520
  Label_incheon  [port_label]  70,116 84x34
  Port_incheon  [marker_port_incheon]  149,102 38x38
  Label_mokpo  [port_label]  53,329 84x34
  Port_mokpo  [marker_port_mokpo]  132,315 38x38
  Label_yeosu  [chip_orange]  194,372 104x34
  Port_yeosu  [marker_port_yeosu]  222,318 48x48
  Label_busan  [port_label]  352,307 84x34
  Port_busan  [marker_port_busan]  317,293 38x38
  Label_pohang  [port_label]  381,226 84x34
  Port_pohang  [marker_port_pohang]  346,212 38x38
  Label_sokcho  [port_label]  320,51 84x34
  Port_sokcho  [marker_port_sokcho]  285,37 38x38
  Label_jeju  [port_label]  125,458 84x34
  Port_jeju  [marker_port_jeju]  148,414 38x38
  Recommended  [marker_recommended]  192,318 38x38
  Frame  [map_frame]  -12,-12 564x548
PortInfo  [panel_plate]  720,704 564x312  mc
  Marker  [marker_port_yeosu]  24,18 64x64
  PortName  [글자 36]  98,20 200x45 "여수항"
  Sea  [글자 22]  98,64 200x28 "남해 서부"
  Recommend  [chip_orange]  412,28 124x32
  Forecast1 ~ Forecast3  [panel_inset]  24,122 164x160
Ship  [panel_plate]  1304,144 336x740  mc
  ShipName  [글자 30]  20,20 296x38 "사랑과 평화 1호"
  Ship  [boat_player_1]  48,54 240x240
  Hp  [글자 22]  70,296 90x28 "선체 100"
  Hold  [글자 22]  210,296 100x28 "어창 24"
  SlotCount  [글자 22]  24,354 288x28 "장비 슬롯 1 / 3"
  Slot1 ~ Slot3  [slot_selected]  24,390 92x92
  GearName  [글자 28]  24,496 288x35 "등불"
  GearInfo  [글자 22]  24,536 288x55 "야간 시야가 30% 넓어지고 밤에 오징어가 모입니다."
  ChangeGear  [버튼]  24,648 288x64
Depart  [버튼]  1304,904 336x112  mc
```

### `03_upgrade`

```text
Dim  [white]  화면 전체
Header  [panel_plate]  280,40 1360x84  mc
  Title  [글자 38]  84,17 300x48 "선체와 장비"
  Resource  [글자 36]  1190,17 136x45 "86"
Hull  [panel_plate]  280,144 496x872  mc
  HullLevel  [글자 34]  28,24 440x42 "선체 2단계"
  Ship  [boat_player_2]  98,66 300x300
  Level1 ~ Level3  [slot_filled]  28,384 140x112
  HpGauge  [gauge_track]  160,534 236x30
  MaxHp  [글자 28]  400,530 68x35 "130"
  SlotPip1 ~ SlotPip3  [hold_cell_target]  164,584 32x32
  NextInfo  [글자 22]  28,662 440x28 "3단계로 올리면 체력 160, 슬롯 3개"
  UpgradeHull  [버튼]  88,706 320x76
  Lack  [글자 22]  28,800 440x28 "자원 74개가 더 필요합니다."
Gears  [panel_paper]  796,144 844x872  mc
  Equipped  [글자 26]  600,32 216x32 "장착 1 / 2"
  Gear1 ~ Gear7  [panel_paper_inset]  24,96 392x174
  Back  [버튼]  428,705 392x72
```

### `07_map`

```text
Dim  [white]  화면 전체
MapPanel  [panel_plate]  270,44 1380x992  mc
  Title  [글자 38]  84,20 560x48 "한반도 연근해 수온 지도"
  Map  [묶음]  36,100 860x828
  Target  [panel_paper]  932,88 412x368
  Legend  [panel_inset]  932,472 412x108
  PortInfo  [panel_inset]  932,596 412x228
  Close  [버튼]  932,846 412x84
```

### `08_port`

```text
Dim  [white]  화면 전체
Receipt  [묶음]  680,98 560x884  mc
  PortName  [글자 44]  40,36 300x55 "여수항 위판장"
  Arrival  [글자 22]  40,96 300x28 "3일차 20:40 입항"
  Label_Target  [글자 30]  40,192 320x38 "등불오징어"
  Value_Target  [글자 30]  320,192 200x38 "14마리"
  Delivered  [글자 32]  320,238 200x40 "30 / 40"
  Delivery  [gauge_track]  40,282 480x26
  Label_Sale1 ~ Label_Sale2  [글자 26]  40,384 320x32 "볕멸치 6마리"
  Value_Sale1 ~ Value_Sale2  [글자 26]  320,384 200x32 "+6"
  Sale  [글자 36]  320,470 200x45 "+12"
  Label_NetRefill  [글자 26]  40,582 320x32 "어망"
  Value_NetRefill  [글자 26]  320,582 200x32 "4회로 충전"
  Label_Repair  [글자 26]  40,624 320x32 "선체 수리"
  Value_Repair  [글자 26]  320,624 200x32 "78에서 100으로"
  Sail  [버튼]  40,710 480x88
  TotalSale  [글자 20]  40,820 480x25 "모은 판매 자원 18은 작전이 끝나면 지급됩니다."
Stamp  [stamp_frame]  1020,132 190x92  mc
CaptainLine  [subtitle_bar]  260,760 380x120  mc
  name_tag  [name_tag]  0,-30 120x38
  Line  [글자 26]  24,24 340x65 "10마리만 더 잡으면 이번 주는 성공이다!"
```

### `09_result_success`

```text
Dim  [white]  화면 전체
Receipt  [묶음]  640,90 640x900  mc
  Operation  [글자 24]  40,38 560x30 "봄 작전 결과"
  Title  [글자 56]  40,74 560x70 "납품 완료!"
  PictureSlot  [slot_paper]  40,164 560x208
  Label_Delivered  [글자 28]  40,400 400x35 "납품"
  Value_Delivered  [글자 28]  400,400 200x35 "40 / 40마리"
  Label_Time  [글자 28]  40,446 400x35 "걸린 시간"
  Value_Time  [글자 28]  400,446 200x35 "5일 9시간"
  Label_Contract  [글자 28]  40,492 400x35 "계약 보상"
  Value_Contract  [글자 28]  400,492 200x35 "+60"
  Label_SaleResource  [글자 28]  40,538 400x35 "판매 자원"
  Value_SaleResource  [글자 28]  400,538 200x35 "+38"
  Reward  [글자 48]  360,612 240x60 "+98"
  Primary  [버튼]  40,694 560x88
  Prepare  [버튼]  40,796 270x64
  Home  [버튼]  330,796 270x64
Stamp  [stamp_frame]  1020,346 220x100  mc
CaptainLine  [subtitle_bar]  300,740 310x120  mc
  name_tag  [name_tag]  0,-30 120x38
  Line  [글자 26]  24,24 276x65 "좋아. 돈방석의 첫 바늘땀이다."
```

### `10_result_fail`

```text
Dim  [white]  화면 전체
Receipt  [묶음]  640,90 640x900  mc
  Operation  [글자 24]  40,38 560x30 "봄 작전 결과"
  Title  [글자 56]  40,74 560x70 "침몰했습니다"
  PictureSlot  [slot_paper]  40,164 560x208
  Label_Delivered  [글자 28]  40,400 400x35 "납품"
  Value_Delivered  [글자 28]  400,400 200x35 "30 / 40마리"
  Label_Cause  [글자 28]  40,446 400x35 "실패 원인"
  Value_Cause  [글자 28]  400,446 200x35 "불법어선과 충돌"
  Label_Time  [글자 28]  40,492 400x35 "버틴 시간"
  Value_Time  [글자 28]  400,492 200x35 "4일 23시간"
  Label_SaleResource  [글자 28]  40,538 400x35 "판매 자원 25%"
  Value_SaleResource  [글자 28]  400,538 200x35 "+8"
  Reward  [글자 48]  360,612 240x60 "+8"
  Primary  [버튼]  40,694 560x88
  Prepare  [버튼]  40,796 270x64
  Home  [버튼]  330,796 270x64
Stamp  [stamp_frame_navy]  1020,346 220x100  mc
CaptainLine  [subtitle_bar]  300,740 310x120  mc
  name_tag  [name_tag]  0,-30 120x38
  Line  [글자 26]  24,24 276x65 "윽.. 해저 부동산까지는 관심 없는데… 꼬르륵."
```

### `11_codex`

```text
Dim  [white]  화면 전체
List  [panel_paper]  270,100 816x860  mc
  Found  [글자 26]  540,30 248x32 "발견 10 / 18"
  Fish_shrimp ~ Fish_sunfish  [slot_paper]  28,92 140x168
Detail  [panel_paper]  1076,100 574x860  mc
  FishSlot  [slot_paper]  28,28 518x260
  Name  [글자 44]  28,306 360x55 "등불오징어"
  Grade  [chip_orange]  436,316 110x32
  Base  [글자 22]  28,364 400x28 "바탕 어종 오징어"
  Temp  [글자 28]  300,422 246x35 "12~20°C"
  Hours  [글자 28]  300,470 246x35 "밤 19~05시"
  Weather  [글자 28]  300,518 246x35 "모든 날씨"
  FirstFound  [글자 28]  300,566 246x35 "남해 서부"
  TotalCaught  [글자 28]  300,614 246x35 "42마리"
  panel_paper_inset  [panel_paper_inset]  28,672 518x72
  Close  [버튼]  28,764 518x68
```

### `15_info`

```text
Dim  [white]  화면 전체
Menu  [panel_plate]  270,150 320x780  mc
  Resume  [버튼]  30,110 260x76
  Info  [버튼]  30,202 260x76
  Settings  [버튼]  30,294 260x76
  Codex  [버튼]  30,386 260x76
  Restart  [버튼]  30,478 260x76
  GiveUp  [버튼]  30,662 260x76
InfoPanel  [panel_paper]  610,150 1040x780  mc
  FishSlot  [slot_paper]  28,104 120x120
  FishName  [글자 36]  168,104 340x45 "등불오징어"
  Temp  [글자 22]  168,156 340x28 "적정 수온 12~20°C"
  Hours  [글자 22]  168,188 340x28 "활동 시간 밤 19~05시"
  Delivered  [글자 36]  780,104 232x45 "16 / 40"
  Delivery  [gauge_track]  560,156 452x28
  InHold  [글자 22]  560,192 452x28 "어창에 8마리 더 있음"
  HoldCount  [글자 34]  260,258 224x42 "11 / 24"
  Cell1 ~ Cell24  [hold_cell_target]  28,312 34x34
  NetCount  [글자 34]  788,258 224x42 "3 / 4"
  Net1 ~ Net4  [slot_paper_selected]  560,306 107x84
  WaterTemp  [panel_paper_inset]  28,468 240x128
  Wind  [panel_paper_inset]  276,468 240x128
  Wave  [panel_paper_inset]  524,468 240x128
  Visibility  [panel_paper_inset]  772,468 240x128
  Forecast1 ~ Forecast3  [panel_paper_inset]  28,654 320x92
```

### `12_pause`

```text
Dim  [white]  화면 전체
Menu  [panel_plate]  270,150 320x780  mc
  Resume  [버튼]  30,110 260x76
  Info  [버튼]  30,202 260x76
  Settings  [버튼]  30,294 260x76
  Codex  [버튼]  30,386 260x76
  Restart  [버튼]  30,478 260x76
  GiveUp  [버튼]  30,662 260x76
Tab1 ~ Tab2  [tab_on]  630,102 160x52  mc
SettingsPanel  [panel_paper]  610,150 1040x780  mc
  Track_sound  [slider_track]  270,70 620x16
  Knob_sound  [slider_knob]  754,61 24x34
  Value_sound  [글자 26]  936,63 60x32 "80"
  Track_music  [slider_track]  270,142 620x16
  Knob_music  [slider_knob]  630,133 24x34
  Value_music  [글자 26]  936,135 60x32 "60"
  Track_wave  [slider_track]  270,214 620x16
  Knob_wave  [slider_knob]  816,205 24x34
  Value_wave  [글자 26]  936,207 60x32 "90"
  Toggle_shake  [checkbox_on]  958,312 38x38
  Toggle_range  [checkbox_off]  958,380 38x38
  Toggle_subtitle  [checkbox_off]  958,448 38x38
  Windowed  [버튼]  636,548 170x60
  Fullscreen  [버튼]  822,548 174x60
  Reset  [버튼]  390,672 290x68
  Save  [버튼]  696,672 300x68
```

### `13_intro`

```text
BarTop  [white]  -960,0 3840x110  tc
BarBottom  [white]  -960,970 3840x110  bc
Subtitle  [subtitle_bar]  510,840 900x96  bc
  Speaker  [name_tag]  0,-34 120x40
  Line  [글자 34]  24,26 852x42 "한반도에서 물고기로 돈방석에 앉고 싶다!!!"
Skip  [subtitle_bar]  1640,996 240x56  br
  Key  [keycap]  14,10 58x34
TutorialCard  [panel_paper]  720,140 480x180  tc
  StepCount  [글자 20]  24,20 432x25 "지금 할 일 1 / 4"
  StepTitle  [글자 32]  24,50 432x40 "잡을 수 있는 곳 찾기"
  Key1 ~ Key2  [keycap]  24,110 34x34
  Hint1 ~ Hint2  [글자 24]  68,113 120x30 "지도 열기"
```
