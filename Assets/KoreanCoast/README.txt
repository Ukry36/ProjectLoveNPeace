# 사랑과 평화 1호 · 한반도 항해

Main 씬에서 Play를 누르고 Game 창을 클릭합니다.

조작
- WASD / 방향키: 화면 기준 이동. W/↑는 화면 위쪽, A/←는 왼쪽으로 이동하며 배 앞머리도 이동 방향을 향합니다. 속도는 16으로 기존의 2배입니다. 가속·감속 관성이 있으며, 비가 내리면 약한 바람에 밀립니다.
- 화면 왼쪽 위 봄·여름·가을·겨울 버튼: 계절 선택.
- 비 내리기: 비 파티클, 계절별 비 텍스처, 조명과 바다색 전환.
- 붉은 북쪽 경계에 진입하면 피격되어 즉시 게임오버됩니다. 다시 출항 버튼으로 재시작합니다.
- 불법어선은 8초마다 35% 확률로 화면 안의 바다에 등장합니다. 최대 3척이며 붉은 표식으로 구분합니다. 현재는 주변 순찰만 하며 추격·약탈·공격은 없습니다. 75초가 지나거나 멀어지면 사라집니다.
- Korea Voyage의 Illegal Fishing Boat Spawner에서 Check Interval, Spawn Chance, Max Active로 등장 주기·확률·최대 수를 조절합니다. 게임오버 중에는 생성과 순찰을 중단합니다.

환경과 경계
- Assets/Assets/Korea/Korea.fbx와 Textures 폴더의 8개 팔레트를 사용합니다.
- 계절은 자동으로 순환하지 않고 선택한 상태를 유지합니다. 기획서의 작전별 계절 고정을 따르되, 현재는 확인용 계절 버튼을 제공합니다.
- Korea Voyage의 Korea Sailing Area에서 Sailing Bounds와 Northern Danger Z를 조절합니다.
- 북쪽 경계는 초기 플레이테스트용 직선 Z=0입니다. 실제 국경·군사분계선·해상 경계 데이터를 재현한 것이 아닙니다.
- 육지는 Land_ 메시를 XZ 평면에 투영해 배의 반경과 이동 경로 전체로 충돌 검사합니다. 높이와 관계없이 육지와 섬으로 들어갈 수 없습니다.
- 배는 Sailing Bounds 안에 제한되며 카메라도 화면 크기를 고려해 같은 범위 안에서 따라갑니다.
- 플레이어 모델은 Korea/marine_assets_21/boat_lv1/full/boat_lv1.fbx입니다. 카메라는 배 중심의 원근 투영 3D 쿼터뷰이며, 대각선 위에서 고정 각도로 따라갑니다.
- 지형의 위치·회전·크기는 Play 전에 설정합니다. 실행 중 바꾸면 KoreaSailingArea.Rebuild()를 호출합니다.

코드에서 변경
- KoreaVoyage.SetSeason(VoyageSeason.Winter)
- KoreaVoyage.SetRain(true)
- KoreaVoyage.IsGameOver: 피격 종료 상태

설정과 확인
- Tools → Love and Peace → Setup Korea Voyage: 아직 구성하지 않은 지도 씬 설정.
- Tools → Love and Peace → Validate Korea Voyage: 시작 위치, 육지 횡단 차단, 북쪽 경계, 외곽 제한 확인.
- 선박 속도와 충돌 반경은 Player - boat_lv1의 Korean Coast Boat Player에서 조절합니다.
- 이 단계는 환경과 항해 구현입니다. 어획·계약·항구 납품·작전 타이머는 포함하지 않습니다.
