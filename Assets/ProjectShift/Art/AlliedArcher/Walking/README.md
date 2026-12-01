# 아군 궁병 Walk 적용

- 원본 Blue Archer FBX는 보존하고 `BlueArcher.fbx` 복사본을 Generic으로 임포트했다.
- 원본에는 Walk 한 개만 존재한다(Blender 1–32, Unity 0–31, 약 1.033초). Loop Time 활성화, Root Motion 비활성화.
- `IdlePlaceholder.anim`은 Walk 첫 포즈의 고정 대기 상태다. 호흡 Idle 또는 Shoot를 제작한 것은 아니다.
- `AlliedArcher.controller`는 Idle/Walk 두 상태를 사용하며 기존 RangedVisual의 실제 이동 판정으로 전환한다.
- Shoot가 없어 hasShoot=false를 유지한다. 기존 RangedAttack의 releaseSeconds 타이머와 1회 발사 방어를 그대로 사용한다. Animation Event는 추가하지 않았다.
- ArcherSoldier 프리팹의 캡슐 Renderer만 숨겼으며 Collider, HP, 공격 컴포넌트는 유지했다. 기존 장비를 LeftHand/BowSocket, RightHand/ArrowSocket 아래로 옮겨 메시를 합치지 않고 손 본을 따르게 했다.
- 프리팹 변경 전 사본은 Source~/ArcherSoldier.before.prefab이다. 원래 AlliedArcherEquipment 프리팹은 변경하지 않았다.

## Unity 확인

1. CastleDefense Play에서 궁병 부대(3·4번)가 파란 궁병 모델로 생성되는지 확인한다.
2. 우클릭 이동·SHIFT 재배치 중 Walk, 정지 후 고정 Idle 자세로 돌아오는지 확인한다.
3. 정지 사격과 재장전이 유지되고 화살이 한 발씩 생성되는지 확인한다. Shoot 모션은 아직 없다.
4. 손 장착 위치는 ArcherSoldier 프리팹의 BowSocket/ArrowSocket 로컬 Transform에서 조정한다. 걷는 각 프레임에서 그립·화살 관통, 정면 방향, 발 미끄러짐은 실제 게임 화면에서 추가 확인한다.
5. 쓰러짐·회복·사망, 부대 선택, 원거리 공격, 근접 병종 및 고블린의 기존 동작도 확인한다.
