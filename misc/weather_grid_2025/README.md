# 2025년 한반도 주변 해상 기상 격자

매월 공통된 연속 336시간을 담은 `buoy_weather_2025_aligned_14day.csv`를 사용했다. 월별 gzip 바이너리와 `manifest.json`은 `Assets/Resources/WeatherGrid`에 있다. Unity가 `TextAsset`으로 읽을 수 있도록 압축 파일 확장자를 `.bytes`로 두었다. `stations.csv`에는 원본에 등장하는 48개 지점의 WGS84 좌표와 기상청 지점정보 링크를 담았다. `22516`은 신창, `22522`는 연평도로 공식 지점번호를 적용했다. 신창의 정렬된 CSV 관측은 모두 비어 있어 지점 목록에 포함하고 보간에서는 제외했다. 좌표는 지점 상세 기록을 기준으로 고정했다. 동해 `22105`의 좌표는 기상청 WIS2 지점 좌표와도 일치한다.

## 범위와 보간

- 격자점은 WGS84 동경 122.75°~132.25°, 북위 31.25°~39.25°에 0.10° 간격으로 배치했다. 파고·파향·파주기·수온은 0.025° 해안선 마스크를 따라 바다로 연결되는 경로의 거리를 사용했다. 풍속·풍향과 대기 항목은 지표상 직선거리를 사용했다.
- 관측의 가중치는 거리에 따라 감소한다. 월 안에서 3시간 이하의 짧은 공백은 양쪽 값으로 보간했고, 더 긴 공백의 앞뒤에는 해당 부이의 가중치를 서서히 줄였다. 외부 재분석 자료를 합성하지 않았으므로 유효 부이에서 먼 해역의 값은 관측 기반 외삽이다. 격자 해상도보다 좁은 수로의 파랑 변형은 해상도를 높이거나 별도 파랑 모델을 적용해야 재현할 수 있다.
- 최대·유의·평균파고는 같은 관측점과 가중치로 보간했다. 세 값이 모두 있고 `최대 ≥ 유의 ≥ 평균 ≥ 0`인 경우를 사용했다. 게임에 쓰는 표면파의 파주기는 0초 초과~30초로 제한했다. 앞뒤 1시간 기압 차가 5 hPa 이내이고 가운데 값이 두 값의 평균에서 20 hPa 넘게 떨어진 경우는 단발성 이상치로 처리했다. 보간 전 제외 건수는 `manifest.json`의 `qualityControl`에 있다. [IOOS QARTOD 표면파 관측 품질관리 지침](https://repository.oceanbestpractices.org/bitstream/handle/11329/291/qartod_wave_data_manual.pdf?isAllowed=y&sequence=1#page=16)
- 풍향은 바람이 **향하는** 동·북 벡터로 저장했다. 파향은 CSV의 각도 관례를 그대로 유지한 사인·코사인 성분 쌍이다. 시공간 보간은 성분 단위로 한 다음 각도를 계산한다. 파향 성분의 크기는 여러 방향이 상쇄되는 정도를 반영한다.
- `sea-mask.bin.bytes`를 gzip으로 압축 해제하면 381×321개의 1바이트 값이 나온다. 남서쪽부터 동쪽, 다음 행은 북쪽으로 진행한다. `0`은 육지, `1`은 외해와 연결된 물, `2`는 이 해상도에서 외해와 연결되지 않은 물이다. 기상 격자는 `1`에 해당하는 격자점만 저장한다.

6시간 간격의 시각마다 부이 하나를 통째로 제외한 뒤 그 좌표의 값을 다시 추정했다. 정렬된 CSV 값과 비교한 유의파고 평균 절대오차는 0.263 m였고, 가장 가까운 유효 부이만 사용한 경우는 0.291 m였다(23,733건). 풍속·풍향을 함께 평가한 바람 벡터 평균 오차는 각각 3.140 m/s와 3.772 m/s였다(23,802건). 이 비교는 부이가 있는 위치를 검증한 결과이며 먼바다의 직접 관측 검증은 포함하지 않는다.

## 파일 읽기

1. `manifest.json`의 월별 `startKst`에 관측 시간 인덱스를 시간 단위로 더한다. 스테이지가 7일을 재생할 경우 시작 인덱스 `0, 24, …, 168` 중 하나를 선택한다.
2. 필요한 `chunks` 항목의 `offset`부터 `bytes` 바이트를 읽어 gzip 멤버 하나를 압축 해제한다. 멤버 하나에는 정렬 시작 시각을 기준으로 24시간이 들어 있다. Unity 재생기는 현재 월의 압축 데이터를 열고 24시간 블록 단위로 복원한다. 스레드를 지원하는 빌드에서는 정상 재생 중 다음 블록을 미리 복원한다.
3. 압축 해제된 순서는 시간 → `fields` → `grid.seaIndices`다. 각 값은 unsigned LEB128 정수를 읽고 ZigZag 역변환한 잔차다. 각 시간·항목의 시작에서 `leftDelta = 0`으로 놓고 `leftDelta += residual`을 계산한다. 항목·격자점의 직전 정수값에 `leftDelta`를 더해 현재 정수값을 복원한다. 직전 정수값의 초기값은 gzip 멤버마다 모두 0이다. 현재 정수값에 `fields[field].scale`을 곱하면 실제 단위의 값이 된다.
4. `seaIndices[i]`를 격자 폭으로 나눈 정수 몫이 행, 나머지가 열이다. 남서 원점에서 열·행에 각각 격자 간격을 곱해 경도·위도를 구한다. 해안에서 공간 보간할 때는 세부 마스크를 함께 읽어 육지 건너편의 격자점을 섞지 않는다.

## Unity 재생

`Main` 씬의 `StageWeatherPlayer`에서 `TryStartStage(latitude, longitude, year, month)`를 호출하면 입력한 해상 좌표에서 해당 월의 7일을 추첨한다. 예를 들어 `TryStartStage(35.25, 124.75, 2025, 1)`로 서해의 1월 스테이지를 시작할 수 있다. Play 시작 시 자동으로 재생할 좌표는 Inspector의 `Starting Latitude`와 `Starting Longitude`에서 지정한다.

`CurrentObservation`과 시간별 `ObservationChanged`는 시작 좌표의 격자값을 제공한다. `TrySample(latitude, longitude, out sample)`로 같은 스테이지 시각에 다른 해상 좌표를 조회할 수 있다. 좌표의 단위는 WGS84 도다. 육지와 격자 밖, 해상으로 연결된 격자점이 없는 좌표는 `false`를 반환한다. `sample.WindEastNorth`는 동쪽과 북쪽을 양의 방향으로 하는 바람 벡터다.

## 출처와 재생성

- 부이 좌표와 지점명은 [기상청 기상자료개방포털 관측지점정보](https://data.kma.go.kr/tmeta/stn/selectStnList.do)에서 가져왔다. 지점별 상세 URL은 `stations.csv`에 있다. 동해 부이는 [기상청 WIS2 지점정보](https://wis2box.kma.go.kr/oapi/collections/stations/items/0-410-0-22105?f=html)와 대조했다.
- 해안선은 Wessel과 Smith의 [GSHHG 2.3.7](https://www.soest.hawaii.edu/pwessel/gshhg/) Full Resolution L1을 사용했다. 원본은 GNU LGPL로 배포된다. `manifest.json`에 사용한 [Shapefile 다운로드 경로](https://media.githubusercontent.com/media/pelson/gshhs-unpacked/master/GSHHS_shp/f/GSHHS_f_L1.shp)와 SHA-256을 기록했다.
- 프로젝트 루트에서 아래 명령으로 재생성할 수 있다. `GSHHS_f_L1.shp`는 다운로드한 해안선 파일 경로로 바꾼다. Node.js 표준 라이브러리만 사용한다.

```powershell
node misc/build_buoy_weather_grid.mjs misc/buoy_weather_2025_aligned_14day.csv misc/weather_grid_2025/stations.csv GSHHS_f_L1.shp Assets/Resources/WeatherGrid
```
