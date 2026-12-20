# 연계판 행동 테이블과 씬 연결

`캐릭터_행동_테이블_연계판_v3.xlsx`의 행동 91개, 고리 24개, 오브젝트 20개, 기로 13개, 엔딩 4개를 사용한다. 유령은 첫 도미노만 밀고(공, 곡 넘기기, 술병, 칠판, 휴대폰, 레코드, 빨간 컵, 네온, 옷장 흔들기), 창문·선풍기·스피커는 인물이 서로에게 반응하며 바꾼다.

Unity 6000.6.5f1에서 `Assets/Scenes/Title.unity`를 열고 재생한다. 씬 파일은 바뀌지 않았다. 타이틀, 조작 키, 층 이동, 배치도 창(**Tools → House Party → 층별 배치도**)은 이전과 같다.

## 무엇이 바뀌었나

| 항목 | 이전 (관찰판) | 지금 (연계판) |
|---|---|---|
| 창문 O18 | 유령이 열고 닫음 | 맥스가 열기 2에서 열고, 노아가 추위 2에서 닫는다. 유령은 살피기 |
| 선풍기 O01 | 유령이 방향을 돌림 | 제스가 춤춘 뒤 켜고, 노아가 끈다. 유령은 살피기 |
| 스피커 끄기 O03 | 유령 | 제이미가 잠들면 제스가 회귀 때까지 끈다 |
| 옷걸이 O16, 예비 옷걸이 | 맥스 E2의 이유 | 삭제. 그 자리(탁구대 옆)에 빨간 컵 O20과 헤드폰 O21 |
| 딜런의 휴대폰 | 2층 협탁에 두고 외출 28분 | 주머니에 넣고 정문 외출 20분 |
| 딜런에게 막히면 | 인물마다 다른 처리 | 복도 수납장에서 담요나 티를 가져다준다 (D70 3분). 그동안에도 계단을 막는다 |
| 게이지 | 취기 | 취기(제이미)·열기(맥스)·추위(노아). 머리 위에 ■□로 표시 |

## 오브젝트 카드

물건 옆에서 Space를 누르면 시간이 멈추고 카드가 뜬다. 제목, 현재 상태 한 줄, 설명, 버튼 하나로 이뤄진다. 유령이 할 수 있는 일이면 노란 버튼(Space 또는 클릭), 못 하는 물건이거나 지금은 안 되면 회색 버튼에 이유가 뜬다. Esc로 닫는다. 계단은 카드 없이 바로 이동한다.

문구는 `Assets/Resources/Party/Observation.json`의 `Objects[]`에 있다. 고치고 플레이를 다시 시작하면 반영된다.

| 필드 | 뜻 |
|---|---|
| `Info` | 카드 설명. 이 물건으로 일어날 수 있는 일을 암시한다 |
| `Button` | 노란 버튼 문구. 비워 두면 유령이 움직일 수 없는 물건 |
| `AltButton` | 켜진 상태의 문구 (레코드 끄기) |
| `Disabled` | 회색 버튼 문구. 비우면 “내 힘으론 움직일 수 없을 것 같다.” |

`build_tables.py`를 다시 돌려도 JSON에서 고친 네 필드는 유지된다. `data_rest.py`의 `CARDS` 값으로 되돌리려면 `--reset-cards`를 붙인다. 버튼이 어떤 동작을 하는지는 `PartyControls.Act`, 상태 한 줄은 `StatusOf`에 있다.

펀치볼(O12)은 실행할 때 작업대 그림 위에 따로 만든다. 작업대 그림(food_table.png)에는 그릇이 없고, `Assets/Resources/Party/PunchBowl.png`(244×218)를 그 그림의 (361, 66) 자리에 올린다. 술병을 넘어뜨리면 같은 크기의 `PunchBowlSpiked.png`로 바뀌었다가 독한 잔을 마시면 돌아온다. 그림을 바꿀 때는 두 파일의 크기와 위치를 그대로 둔다.

## 연출과 화면

- **로딩**: 타이틀에서 시작을 누르면 암전 뒤 로딩 화면(제목, 진행 막대, 한 줄 팁)이 뜬다. 문구와 최소 표시 시간은 Title 씬 `SceneTransitionManager`의 인스펙터에서 바꾼다.
- **인트로** (씬을 불러온 첫 회차만): 검은 화면 → 밝기 5% → 옷장 앞의 딜런이 말풍선으로 한마디 → 딜런이 1층으로 내려감 → 5초 동안 밝아지며 유령이 옷장에서 방 가운데로 떠오른다. Esc나 Enter로 건너뛴다.
- **첫 하강**: 유령이 처음 1층에 내려오면 유령만 빼고 화면이 회색으로 멈추고, 유령의 대사 뒤에 시계가 위에서 내려오며 색이 돌아온다. 파티 시계는 이때부터 흐른다. 자정 회귀 뒤에는 연출 없이 바로 시작한다.
- 대사, 밝기, 밝아지는 시간은 `PartySimulationManager` 인스펙터의 Cinematics 항목, 나머지 구간 길이는 `PartyCinematics.cs` 위쪽 상수에 있다. 어둡게 하는 것은 화면 앞의 검은 스프라이트, 회색은 URP 볼륨(Color Adjustments)을 실행 중에 만들어 쓴다.
- **음악**: `Resources/Party/Music`의 두 곡을 쓴다. 평소에는 8bit 곡이 반복되고, 스피커에서 신나는 곡을 틀면 디스코 곡이 처음부터 나와 적어도 10초 들리고 3초에 걸쳐 잦아든다. 2층에서는 같은 음악이 저역만 남아 먹먹하고 작게 들린다. 제스가 스피커를 끄면 조용해진다. 음량, 2층 음량, 차단 주파수는 `PartySimulationManager` 인스펙터의 Music 항목.
- **TV** (O23): 소파 맞은편에 뒷면이 보이게 서 있다. 켜져 있는 동안 위쪽에 방송 문구가 흐릿하게 지나간다 (`Observation.json`의 `Broadcast`, 지직거릴 때는 `BroadcastStatic`). 유령이 건드리면 3분 동안 지직거리고, 소파의 노아가 "이거 왜 이래?" 하며 채널을 돌린다. 제이미가 잠들면 노아나 제스가 끈다.
- **빨간 컵과 헤드폰**: 탁구대 위 네트 왼쪽. 컵이 쏟아지면 노아가 경기에서 빠져 계단 쪽 협탁에 헤드폰을 말리고, 경기가 끝나면 제이미(없으면 맥스)가 컵을 치운다. 헤드폰을 벗은 노아는 `noah_off` 시트로 그린다. 소품 그림은 `Resources/Party/Props`.
- **효과음**: `Resources/Party/Sfx`의 WAV를 이름으로 불러 쓴다 (`PartySound.cs`의 `Sfx`). 다른 층에서 난 소리는 작게 들린다. 음량은 인스펙터의 Sound effects 항목.

  | 소리 | 나는 때 |
  |---|---|
  | wardrobe_shake / wardrobe_open | 옷장 흔들기(0.36초 간격으로 두 번, 문도 두 번 흔들림) / 누군가 옷장을 열기 시작할 때 |
  | window_open / window_close | 맥스가 창문을 열 때 / 노아가 닫을 때 |
  | fan_start | 제스가 선풍기를 틀 때 |
  | pingpong_bounces | 유령이 공을 굴릴 때 |
  | pingpong_hit_01~03, beerpong_plop | 경기 중 불규칙하게. 여섯 번에 한 번은 컵에 퐁당. 컵을 넘어뜨릴 때도 퐁당 |
  | bottle_pour | 술병을 넘어뜨릴 때, 제이미가 칵테일을 만들기 시작할 때(작게) |
  | phone_vibrate_ring | 휴대폰 진동 |
  | neon_on / neon_off | 네온을 켤 때 / 제스가 끄거나 촬영이 끝날 때. TV가 지직거릴 때도 neon_on을 작게 |
  | record_needle | 레코드를 켤 때. 0.38초 뒤 Window Seat(`Music/WindowSeat.ogg`)가 시작된다 |
  | stairs_up / stairs_down | 유령이 층을 옮길 때, 누군가 계단을 올라갈 때(작게) |
  | ui_click / ui_confirm / ui_back | 카드 열기와 버튼 / 노란 버튼 실행 / 닫기 |

  bottle_break, phone_vibrate, phone_ring, step_* 는 넣어 두기만 하고 아직 쓰지 않는다.
- **시계**: 화면 위 가운데의 알약 모양. 시각, 회차, 자정까지 남은 분, 진행 막대. 23:30부터 색이 바뀐다. 시계 오른쪽의 네 버튼(II, 0.5, 1, 1.5)으로 멈추거나 속도를 바꾼다. 키는 P, 1, 2, 3.
- **말풍선**: 글자가 하나씩 나타난다. 속도는 말풍선 프리팹 `SpeechBubbleView`의 `Characters Per Second`.
- **옷장**: 2층 배경(`2floor.png`)에서 닫힌 문으로 고쳤다. 원래의 열린 문 그림은 `Resources/Party/ClosetOpen.png`로 옮겨 엔딩 때 겹쳐 보여 준다.
- 플레이 모드 테스트 스크립트는 맨 앞에서 `m.SkipCinematics()`를 부른다.

## 고리 요약

- **열기** 맥스: 공을 꺼낼 때마다, 선수로 뛴 경기가 끝날 때마다 +1. 2에서 창문을 열고, 3에서 주방 건배, 4에서(노아가 창문을 닫았다면) 딜런 티를 빌리러 2층으로 간다. 열린 창문은 8분마다 -1. 열기 2 이상이면 노아가 창문을 닫지 못하게 한다.
- **추위** 노아: 소파 근처에서 1분마다 바람 하나당 2점(후드집업을 입으면 1점), 6점에 한 단계. 1에서 후드집업, 2에서 바람 끄기, 3에서 "왜 이렇게 춥지" → 제스가 담요 위치를 알려 준다. 헤드폰을 쓰고 있으면 못 듣는다.
- **취기** 제이미: 정각 칵테일과 건배. 마시기 전 2 이상이면 흘린다. 처음 3이 되면 비틀거리고 딜런이 5분 동안 물을 챙긴다. 4가 되면 소파에서 잔다.
- **건배 구역**: 1층은 한 공간이지만 거실(왼쪽 위), 주방(오른쪽 위), 홀(아래)로 나눈다. 신나는 곡 건배(M10)는 홀에 있는 제이미만, 찬 캔 건배(M43)는 주방에 있는 제이미만 받는다. `PartySimulationManager.ZoneOf`가 탁구대 위쪽 가장자리와 네온 스위치의 세로선으로 판정한다.
- **딜런의 빈틈**: 휴대폰(20분), 제이미 물 챙기기(5분). 비어퐁은 불러도 거절한다. 위층 음악이 들릴 때 계단에 있으면 10분간 옷장 앞을 지킨다.

## 엔딩과 검산

| 경로 | 조작 예시 (기본 대진) | 발견 |
|---|---|---|
| E2 맥스 ★ | 공 21:19, 21:22, 21:43, 21:46 · 휴대폰 21:46 | 21:53 |
| E1 제이미 ★★ | 술병 21:40 · 휴대폰 23:11 · 네온 23:12 | 23:16 |
| E4 노아 ★★★ | 빨간 컵 21:12 · 공 21:19, 21:22, 21:25 · 휴대폰 21:43 | 21:47 |
| E3 제스 ★★★ | 술병 21:40 · 레코드 22:15 · 곡 22:26, 22:36 · 휴대폰 22:40 · 옷장 22:46 | 22:47 |

`Tests/Party/Headless`는 Unity 없이 판정 코드를 돌리는 검사다. `PartyState`, `PartyActions`, `PartyMap`, `PartyEvents`, `PartyObjects`, `PartySimulationManager`, `PartyNpc`를 그대로 컴파일하고 UnityEngine은 `Stubs.cs`의 최소 대역으로 바꾼다. 인물 위치는 `scene.json`(SampleScene에서 뽑은 기준점 좌표)을 쓰고 가구 충돌은 생략한다.

```sh
cd Tests/Party/Headless
dotnet build && dotnet bin/Debug/net8.0/sim.dll ../../.. scene.json
```

시나리오 12건(무개입, 엔딩 4개, 막힘, 헤드폰, 후드집업 선점, 위층 음악 재시도, 사진, 자정, 무작위 입력 200회차)이 통과한다. 같은 시나리오를 플레이 모드에서 돌리려면 `Tests/Party/ObservationTests.cs`를 쓴다. 스프라이트, 말풍선, HUD, 소품 그리기(`PartyControls`, `PartyHud`, `PartyRoomProps`, `PartySprite`)는 대역 API로 컴파일만 확인했고 Unity 에디터에서 실행해 보지는 못했다.

## 데이터 수정

원본은 `Tools/Party/data_chars.py`(행동)와 `data_rest.py`(규칙, 고리, 오브젝트, 기로, 엔딩, 검산)다.

```sh
python3 Tools/Party/build_tables.py                      # → Assets/Resources/Party/Observation.json
python3 Tools/Party/build_xlsx.py 연계판.xlsx             # → 엑셀 (openpyxl 필요)
```

- 행동의 목적지(`Place`), 클립, 다음 행동, 오브젝트 기준점은 `build_tables.py`의 표에 있다. 새 행동을 넣으면 `PLACES`에 목적지를 꼭 적는다.
- 수치는 `Observation.json`의 `Rules`: `HeatWindow 2`, `HeatToast 3`, `HeatMax 4`, `CoolMinutes 8`, `JessHotMinutes 8`, `ColdStep 6`, `ColdMax 3`, `ColdRetry 5`. 딜런이 계단을 비우는 행동은 `StairsFreeDuring`, 방을 지키는 행동은 `ClosetGuards`.
- 조건문은 C#에 있다. 인물 사이의 고리는 `PartyEvents.cs`, 한 행동이 끝났을 때의 결과는 `PartySimulationManager.Complete`, 유령 조작은 `PartyObjects.cs`.
- 오브젝트 ID에는 빈 번호가 있다(O14, O16). `PartyActions.Data.ObjectFor(번호)`로 조회한다.
- 빨간 컵과 헤드폰, 담요, 여벌 티는 `PartyRoomProps.cs`가 실행 중에 도트로 그린다. 씬의 `SpareHanger` 기준점을 컵 자리로, `HallCabinet`을 수납장으로 쓴다. `Hanger`, `Blanket` 기준점은 남아 있지만 쓰지 않는다.
- 스프라이트 시트는 그대로다. 새 행동은 기존 클립을 쓴다(예: 제이미 J72 `sit`, 딜런 D21 `carry`, 맥스 M43 `toast`). 스프라이트를 다시 가져올 때는 `import_sprites.py`를 쓴다.
