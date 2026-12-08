# TRUST NO ONE – UI 테마 가이드

로고·메인 배경(남색 우주 + 아이스 블루 네온 + 로우폴리)에 맞춘 공통 UI 스프라이트 세트.
모든 UI는 이 폴더의 스프라이트와 아래 색상·폰트를 사용해 통일한다.

## 디자인 규칙
- 형태: **좌상단·우하단 모서리를 사선으로 자른(Chamfer) 사각형**이 기본. 둥근 모서리 사용 금지.
- 패널: 반투명 남색 + 얇은 파란 테두리, 잘린 모서리에 밝은 하이라이트.
- 강조색은 한 화면에 하나만 (기본 파랑, 경고 주황, 위험 빨강, 완료 초록).
- 모든 스프라이트는 9-slice 테두리가 설정되어 있음 → Image **Type = Sliced** 로 사용.

## 색상 팔레트
| 용도 | HEX |
|---|---|
| 배경 가장 어두운 | `#070D1C` |
| 패널 상단 / 하단 | `#14233F` / `#0A1327` |
| 기본 라인(파랑) | `#3F8CFF` |
| 하이라이트(아이스) | `#A6E0FF` |
| 본문 텍스트 | `#EAF4FF` |
| 보조 텍스트 | `#8FA6C8` |
| 비활성 텍스트 | `#5B6E8C` |
| 경고(주황) | `#FFB547` |
| 위험 / 살인마 | `#E53935` |
| 완료 / 준비 | `#7CFC7C` (버튼은 `#3ED27C`) |

## 폰트 (TextMeshPro)
- 제목·버튼: `NotoSansKR-Bold SDF`
- 본문·설명: `NotoSansKR-Medium SDF`
- 크기 기준(1920x1080 Canvas): 제목 36 / 패널 헤더 28 / 버튼 26 / 본문 22 / 보조 18

## 스프라이트 목록
| 폴더 | 스프라이트 | 용도 |
|---|---|---|
| Panels | `Panel_Main` | 큰 창(방 목록, 설정, 결과) |
| | `Panel_Popup` | 팝업(닉네임, 초대, 레벨 보상) |
| | `Panel_Warning` | 경고·긴급 팝업(주황) |
| | `Panel_Sub` | 패널 안쪽 구역 |
| | `Panel_Hud` | 인게임 HUD(미션 목록, 미니맵 틀) – 반투명 |
| | `Panel_Header` | 창 제목 바, 타이머 |
| | `Panel_Tooltip` | 상호작용 안내, 툴팁 |
| Buttons | `Btn_{Primary,Secondary,Danger,Success}_{Normal,Hover,Pressed,Disabled}` | 일반 버튼 |
| | `Btn_Icon_*` | 정사각 아이콘 버튼(설정, 나가기, 닫기) |
| | `Tab_On / Tab_Off` | 탭 |
| Controls | `Input_Normal / Input_Focus` | TMP InputField |
| | `Toggle_Bg / Toggle_Check` | 체크박스 |
| | `Switch_Off / Switch_On / Switch_Knob` | 스위치형 토글 |
| | `Slider_Track / Slider_Fill / Slider_Handle` | 볼륨 등 슬라이더 |
| | `Bar_Bg / Bar_Fill / Bar_Fill_Tint` | 진행도·경험치 바 (`Tint`는 흰색 → Image.color로 색 지정) |
| | `Scroll_Track / Scroll_Handle` | 스크롤바 |
| Lists | `Row_Normal / Row_Hover / Row_Selected` | 방 목록·플레이어 목록 행 |
| | `Slot_Normal / Slot_Selected` | 인벤토리 슬롯 |
| Badges | `Hex_Citizen / Hex_Killer / Hex_Neutral` | 역할 아이콘 테두리 (`Assets/Icon` 아이콘과 함께) |
| | `Tag` | 상태 라벨(대기 중/게임 중) – 흰색, Image.color로 색 지정 |
| Decor | `Divider` | 구분선 |
| | `Vignette / Vignette_Red` | 화면 가장자리 어둡게 / 위험 연출 |
| | `GlowDot` | 빛 점, 마커 |
| | `FacetOverlay` | 로우폴리 무늬 (Image Type = Tiled, 알파 0.03~0.08) |
| Icons | `Icon_*` (Close, Check, Plus, Minus, Back, Next, Play, Gear, Lock, User, Crown, Exit, Warning) | 흰색 64px, Image.color로 색 지정 |

## Unity 적용 방법
1. **버튼**: Image에 `*_Normal` 지정 → Button `Transition = Sprite Swap`
   - Highlighted / Selected: `*_Hover`, Pressed: `*_Pressed`, Disabled: `*_Disabled`
   - 버튼 스프라이트에는 바깥 빛 여백(12px)이 포함되어 있으므로 텍스트는 안쪽 여백을 두고 배치.
2. **패널**: Image Type `Sliced`, `Pixels Per Unit Multiplier`로 테두리 두께 조절(작은 창은 1.5~2).
3. **슬라이더**: Background = `Slider_Track`, Fill = `Slider_Fill`, Handle = `Slider_Handle`.
4. **InputField**: 기본 `Input_Normal`, 선택 시 `Input_Focus` (Sprite Swap 또는 Selected 스프라이트).
5. 기존 기본 흰 사각형(UISprite) Image들을 위 스프라이트로 교체하고 Image.color는 흰색(255,255,255)으로 둔다.
   (Tint 계열 `Bar_Fill_Tint`, `Tag`, `Icon_*`만 색을 바꿔 사용)

## 화면별 추천 조합
- **메인/로비**: 배경 + `Vignette` → `Panel_Main` + `Panel_Header` → `Row_*` 목록 → 하단 `Btn_Secondary(돌아가기)` / `Btn_Primary(방 만들기)` / `Btn_Success(입장·준비)`
- **대기실**: 플레이어 목록 `Row_*`, 준비 상태 `Tag`(초록/회색), 방장 `Icon_Crown`(#FFB547)
- **인게임 HUD**: `Panel_Hud`(미션 목록) + `Bar_Bg/Bar_Fill`(진행도), 상단 타이머 `Panel_Header`, 인벤토리 `Slot_*`, 역할 `Hex_Citizen/Killer`
- **결과 화면**: 시민 승리 `Panel_Main`, 살인마 승리 `Panel_Main` + `Vignette_Red`
- **경고/사보타주**: `Panel_Warning` + `Icon_Warning`(#FFB547), 긴급 시 `Vignette_Red`
