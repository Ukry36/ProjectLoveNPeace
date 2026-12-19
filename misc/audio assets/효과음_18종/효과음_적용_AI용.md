# 사랑과 평화 1호 효과음 적용 (AI 작업용)

이 문서를 읽는 AI에게: 아래 표대로 효과음 18개를 게임에 넣으세요. 먼저 게임 코드에서 각 상황이 일어나는 곳을 찾고, 그 자리에서 소리를 틀면 됩니다.

- 버전: v0.1 (2026-12-19)
- **확정**은 팀이 정한 것이다. 바꾸지 않는다
- **제안**은 팀이 아직 정하지 않은 값이다. 인스펙터에서 바꿀 수 있게 변수로 둔다
- 소리 크기는 파일끼리 이미 맞춰 두었다. 처음에는 모두 볼륨 1로 시작한다

## 1. 언제 트는가

"건너뛰기"는 파일 앞의 조용한 부분이다. 그 시간부터 재생해야 동작과 소리가 맞는다.

### 한 번 트는 소리

| 파일 | 트는 순간 | 건너뛰기 | 구분 |
|---|---|---|---|
| `ui_open.mp3` | 큰 지도, 조업 정보, 도감, 설정을 열 때 | 0초 | 제안 |
| `ui_close.mp3` | 위 화면을 닫을 때 | 0초 | 제안 |
| `ui_upgrade.mp3` | 선체 강화나 장비 구매에 성공했을 때. 자원이 모자라 실패하면 틀지 않는다 | 0초 | 제안 |
| `fishing_net.mp3` | 던진 어망이 **바다에 닿는 순간**. 버튼을 누른 때나 던지기 시작한 때가 아니다 | 0.1초 | 확정 |
| `fishing_success.mp3` | 물고기가 한 마리라도 잡혔을 때. 여러 마리여도 한 번만 튼다. 빈 어망이면 틀지 않는다 | 0.15초 | 제안 |
| `harpoon_shoot.mp3` | 작살을 쏘는 순간 | 0.1초 | 제안 |
| `ship_damaged.mp3` | **우리 배만** 피해를 입었을 때. 불법어선이 맞을 때는 틀지 않는다 | 0.5초 | 확정 |
| `ship_sink.mp3` | **우리 배와 불법어선 모두** 침몰할 때. 침몰 움직임의 첫 프레임에 맞춘다 | 0초 | 확정 |
| `ship_idle_random.mp3` | 뱃고동. **운항 중에 무작위 간격**으로 | 0초 | 확정 |
| `enemy_alert.mp3` | 불법어선이 다가와 빨간 화살표(`EnemyArrow`)가 켜지는 순간 | 0.15초 | 제안 |
| `event_lightning_warning.mp3` | 낙뢰가 떨어지기 3초 전 | 0초 | 제안 |
| `event_lightning_strike.mp3` | 낙뢰가 바다에 떨어지는 순간 | 0.55초 | 제안 |

### 계속 트는 소리

| 파일 | 시작 | 끝 | 구분 |
|---|---|---|---|
| `ship_move.mp3` | 배가 움직이기 시작할 때 0.5초 동안 커진다 | 멈추면 1초 동안 작아진다 | 제안 |
| `weather_rain.ogg` | 비가 내리기 시작할 때 2초 동안 커진다 | 비가 그치면 2초 동안 작아진다 | 확정 |
| `weather_snow.ogg` | **눈 날씨 이벤트**가 시작될 때. 비와 같은 방식이다 | 눈이 그치면 2초 동안 작아진다 | 확정 |
| `weather_wind.mp3` | 풍속이 **기준 이상**일 때 2초 동안 커진다 | 기준 아래로 내려가면 2초 동안 작아진다 | 확정 (기준 값은 제안) |
| `event_whirlpool.mp3` | 소용돌이가 생길 때 그 자리에서 | 사라질 때 | 제안 |
| `event_waterspout.mp3` | 용오름이 생길 때 그 자리에서 | 사라질 때 | 제안 |

## 2. 자세한 규칙

### 바람

- 제안 값: 풍속 10m/s 이상이면 켜고, 8m/s 아래로 내려가면 끈다. 켜는 값과 끄는 값이 달라야 기준 근처에서 소리가 깜빡이지 않는다.
- 비나 눈과 함께 들려도 된다.

### 뱃고동

- 배가 움직이는 동안에만 시간을 센다. 멈추면 세던 시간을 그대로 둔다.
- 제안 값: 30~70초 사이에서 매번 새로 뽑는다.
- 같은 소리가 지겹지 않게 `pitch`를 0.95~1.05 사이에서 바꾼다.

### 낙뢰

3D 움직임 `event_lightning_anim`은 시작하고 0.75초에 번개가 떨어진다. 떨어지는 순간을 0초로 잡으면 이렇게 된다.

| 시점 | 할 일 |
|---|---|
| -3초 | `event_lightning_warning` |
| -0.75초 | `event_lightning_anim` 재생 |
| 0초 | `event_lightning_strike`를 0.55초 지점부터 재생. 피해 판정도 이때 |

### 어망

1. 던진다. 소리가 없다.
2. 어망이 바다에 닿는다. `fishing_net`을 튼다.
3. 잡은 결과가 정해진다. 잡혔으면 `fishing_success`를 튼다. 앞의 소리가 남아 있어도 끊지 않는다.

### 침몰과 피해

- 우리 배가 가라앉는 피해를 입으면 `ship_sink`만 튼다. `ship_damaged`와 겹치지 않는다.
- 피해가 잇따라 들어와도 `ship_damaged`는 0.3초에 한 번까지만 튼다. (제안)
- 불법어선의 침몰은 그 배가 있는 자리에서 나는 소리로 튼다.

### 적 접근

- 적 한 척에 한 번만 튼다. 화살표가 깜빡이거나 다시 켜져도 15초 안에는 다시 틀지 않는다. (제안)

### 거리

`event_whirlpool`, `event_waterspout`, 불법어선의 `ship_sink`는 멀수록 작아진다. `Spatial Blend`를 1로 한다. 위에서 내려다보는 게임이라 `AudioListener`를 카메라에 두면 늘 멀게 들린다. 우리 배에 둔다. 나머지는 `Spatial Blend` 0이다.

### 화면을 열어 시간이 멈출 때

`Time.timeScale = 0`으로는 소리가 멈추지 않는다. `AudioListener.pause = true`를 함께 쓴다. `ui_`로 시작하는 소리를 트는 `AudioSource`는 `ignoreListenerPause = true`로 두어 계속 들리게 한다.

## 3. 유니티 설정

| 파일 | Load Type | Loop |
|---|---|---|
| 한 번 트는 소리 | Decompress On Load | 끔 |
| `weather_rain`, `weather_snow`, `weather_wind`, `ship_move`, `event_whirlpool`, `event_waterspout` | Compressed In Memory | 켬 |

- 오디오 믹서를 쓰면 설정 화면의 "전체 소리", "효과음"에 맞춰 나눈다. 여기 있는 18개는 모두 효과음이다.
- `weather_rain`, `weather_snow`는 끝과 처음이 이어지게 만들었다.
- `weather_wind`, `event_waterspout`, `event_whirlpool`은 파일 끝에서 소리가 작아진다. 반복하면 한 번씩 잦아드는 느낌이 난다.

앞부분을 건너뛰어 트는 방법

```csharp
// PlayOneShot은 중간부터 틀 수 없다
void PlayFrom(AudioSource source, AudioClip clip, float skip)
{
    source.clip = clip;
    source.time = skip;
    source.Play();
}
```

같은 `AudioSource`로 새 소리를 틀면 앞의 소리가 끊긴다. 한 번 트는 소리용으로 `AudioSource`를 8개쯤 만들어 돌아가며 쓴다.

## 4. 아직 없는 소리

아래는 파일이 없다. 다른 효과음으로 대신하지 말고 비워 둔다.

- 버튼을 누를 때
- 입항, 납품과 판매 정산
- 작전 성공, 작전 실패
- 작살이 불법어선에 맞을 때, 불법어선 나포
- 어획물 약탈
- 상어, 크라켄 출현
- 배경음악, 기본 파도 소리

## 5. 확인할 것

- [ ] 어망이 물에 닿는 순간과 `fishing_net`이 맞는다
- [ ] 빈 어망에는 `fishing_success`가 나지 않는다
- [ ] 우리 배가 맞으면 바로 `ship_damaged`가 들리고, 불법어선이 맞을 때는 들리지 않는다
- [ ] 우리 배와 불법어선이 침몰할 때 모두 `ship_sink`가 들린다
- [ ] 뱃고동은 움직일 때만, 매번 다른 간격으로 들린다
- [ ] 눈이 내릴 때 `weather_snow`가, 비가 내릴 때 `weather_rain`이 들린다
- [ ] 풍속이 기준을 넘을 때만 `weather_wind`가 들린다
- [ ] 번개가 떨어지는 순간과 `event_lightning_strike`가 맞는다
- [ ] 화면을 열면 바다 소리가 멈추고, 닫으면 이어진다

끝나면 찾지 못한 상황과 바꾼 제안 값을 사람에게 알린다.

## 6. 파일 목록

| 파일 | 길이 | 원래 이름 |
|---|---|---|
| `ui_open.mp3` | 0.8초 | ui_open |
| `ui_close.mp3` | 0.8초 | ui_close |
| `ui_upgrade.mp3` | 2.1초 | upgrade |
| `ship_move.mp3` | 44초 | ship_move |
| `ship_idle_random.mp3` | 2.4초 | ship_Random_idle |
| `ship_damaged.mp3` | 1.2초 | ship_damaged |
| `ship_sink.mp3` | 2.1초 | ship_dead |
| `fishing_net.mp3` | 4.5초 | fishing |
| `fishing_success.mp3` | 1.4초 | fishing_sucess |
| `harpoon_shoot.mp3` | 1.5초 | shooting |
| `enemy_alert.mp3` | 5.4초 | enemy_alert |
| `event_lightning_warning.mp3` | 3.1초 | event_thunder_waiting |
| `event_lightning_strike.mp3` | 7.2초 | event_thunder |
| `event_whirlpool.mp3` | 60초 | event_waterswirl |
| `event_waterspout.mp3` | 5.7초 | event_watertornado |
| `weather_wind.mp3` | 13초 | wind |
| `weather_rain.ogg` | 1분 (반복용) | raining |
| `weather_snow.ogg` | 1분 (반복용) | snowing |
