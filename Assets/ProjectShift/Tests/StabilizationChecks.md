# 게임잼 전투 안정화 확인

## 수정 원인과 규칙

- 궁병: RangedAttack은 감지 범위를 공격 사거리로 잘라 탐색했고, Squad의 정지 회전과 방향 제어가 겹쳤다. 감지는 detectionRange, 사격은 attackRange를 사용한다. RangedAttack이 정지 표적을 추적할 때 Squad는 방향을 덮어쓰지 않는다. Y축 회전 후 fireAngle 안에서만 조준/발사를 허용한다.
- 아군/고블린 궁수의 Head→headfront는 Unity +Z 방향이며 Apply Root Motion=false다. 불필요한 FBX/Visual 축 보정은 하지 않았다. Shoot 이벤트와 타이머는 기존 TryRelease의 released/state 검사를 공유한다.
- 타일: BattlefieldGrid가 다른 활성 부대의 현재 중심, 실제 병사 공간, 목적지 진형을 조회한다. 목적지를 변경하면 이전 예약은 즉시 사라진다. 비활성화/전멸 부대는 점유하지 않는다. 경로 중 점유 타일은 기다리며, 자동 교통 우회는 없다.
- 크리스탈: 타일 일괄 차단은 없음. 진형을 뺀 타일의 실제 여유 폭으로 대체 후보를 계산한다. 배치 가능성과 직선 경로 가능성은 별개다. 벽/받침대를 우회해야 하는 아군 이동은 통로 타일을 나눠 지정한다.
- 고블린: 크리스탈 Transform은 계속 유지되고 있었다. 직선 이동과 짧은 옆걸음만 있어 성벽을 우회하지 못했다. CastleApproachRoutes의 21개 월드 경유점 중 실제 캡슐 통과 가능한 연결을 사용한다. 0.5초 간격 및 경유점 도착 시 갱신하며, 기존 자리 예약/고블린 간 거리 검사는 유지한다.
- 맵: 북쪽 Fort_Gatehouse_N_Open은 실제 통로가 있다. 반지름 .24, 중심 Y=.48로 측정한 통과 가능 중심 범위는 약 5.25유닛이다(샘플 간격 .05). 성벽/탑/나무/받침대 Collider와 원본 메시를 제거하지 않았다. 모든 임의의 망루 사이 틈을 문으로 간주하지 않는다.
- 입력: 바닥 전용 Collider.Raycast를 이미 쓰고 있어 다른 오브젝트가 먼저 맞는 방식은 아니었다. 실패 원인이 표시되지 않아 배치/경로 거부와 클릭 실패를 구분하기 어려웠다. 활성 카메라의 화면 Ray와 평평한 바닥면의 교점으로 줌/near plane/1000 거리 제한 영향을 제거했다. UI 차단, 타일/공간/예약 거부 사유를 Last Input Result로 구분한다.

## Inspector

- RangedWeaponData: Detection Range / Attack Range(기존 값 유지)
- RangedAttack: Turn Speed=360도/초, Fire Angle=8도
- Squad: Placement Search Rings(기본 4), 기존 인원/간격
- Battlefield의 CastleApproachRoutes: 월드 경유점 Points, Obstacles(8번 레이어)
- SquadInput: Log Input Diagnostics. 클릭할 때만 로그를 남기며 Last Input Result에서 마지막 결과를 확인한다.

## 직접 테스트

1. 궁병에게 감지 범위 안·사거리 밖 적을 배치: 바라보기만 해야 한다. 사거리 안으로 이동하면 몸이 정렬된 뒤 한 발씩 발사해야 한다.
2. 조준 중 이동/SHIFT/타겟 사망을 시험한다. 이동 중 새 발사가 없어야 하며 이미 날아간 화살은 유지한다.
3. 다른 부대의 현재 타일과 이동 목적지를 우클릭: 안내 후 거부. 목적지 변경/전멸/탈출 후 다시 사용 가능해야 한다.
4. 9/12/16명과 밀집·일자·쐐기로 크리스탈 주변을 시험한다. 진형 전체가 안전한 후보만 허용하고 통로 없는 벽 건너 명령은 거부한다.
5. 고블린을 서쪽/동쪽 벽 밖과 북쪽 성문 밖에 배치해 크리스탈 접근을 확인한다. 여러 마리의 양방향 혼잡에는 완전한 교통 해결을 보장하지 않는다.
6. 줌 6/16/40과 WASD 이동 후 화면의 같은 타일을 클릭한다. UI 위 입력은 차단되고 전장 밖은 거부되어야 한다. 기존 코드에 가운데 버튼 드래그 구현은 없었으며 이번에도 새 기능으로 추가하지 않았다.
7. HP·쓰러짐·사망·SHIFT·승리·점령·후퇴와 각 애니메이션의 실제 화면 체감을 확인한다.

자동 검사 결과는 Logs/StabilizationChecks.result와 Logs/StabilizationPlay.result에 기록한다. 전자는 씬 Physics/투영 검사이며 수동 플레이와 다르다. 원본 모델, BattleTest 씬, Animator 에셋 및 전투 수치는 이번 변경에서 수정하지 않았다.
