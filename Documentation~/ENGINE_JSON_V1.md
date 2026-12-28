# Branchy Engine JSON — Schema v1

> 게임 엔진이 읽는 Branchy 의 공식 내보내기 포맷. 소스 of truth 는 `shared/engine-schema.ts` 의 zod 스키마이며, 이 문서는 그 설명이다. 두 파일이 어긋나면 zod 가 맞다. 생성: `buildEngineDocument()` (`client/src/lib/scenario-utils/export-json.ts`). 테스트: `tests/engine-schema.test.ts`.

## 버전 규칙

- `schemaVersion: 1`. 필드 **추가** 는 1 유지. 이름 변경·삭제·의미 변경은 2 로 올리고 임포터가 숫자로 분기한다.
- 임포터는 모르는 필드를 무시해야 한다(forward-compatible).

## 문서 구조

```jsonc
{
  "schemaVersion": 1,
  "generator": "branchy",
  "exportedAt": "2026-10-23T00:00:00.000Z",
  "project": { "id": "p1", "name": "Demo", "locales": ["en", "ko"] },
  "variables": [
    { "name": "Affection", "type": "number", "initial": 0 },
    { "name": "met_bob",   "type": "boolean", "initial": false, "description": "..." }
  ],
  "sheets": [
    { "id": "s1", "name": "Episode 1", "nodes": [ /* EngineNode[] */ ] }
  ]
}
```

| 필드 | 타입 | 설명 |
|---|---|---|
| `project.locales` | `string[]` | 번역을 포함해 내보낸 경우 프로젝트의 지원 로케일. 번역 제외 시 `[]` |
| `variables[]` | `VariableDef` | `name` 은 식별자(`[A-Za-z_][A-Za-z0-9_]*`), `type` ∈ `number \| boolean \| string`, `initial` 은 타입에 맞는 초기값(항상 존재) |
| `sheets[]` | | 프로젝트의 시트(에피소드) 순서대로. `nodes` 는 아래 EngineNode |

## EngineNode

노드 하나 = `nodeId` 가 있는 행 하나. `nodeId` 가 없는 행(이어지는 대사)은 직전 노드의 `dependents` 로 접힌다. 레이아웃 전용 타입(구분선 등)은 제외된다.

**Choice · Condition 행은 그 행을 Next 로 가리키는 노드의 `choices` / `conditions` 가 된다** (2026-12-13, 풀리뷰 3 차 V-2i — 앱이 플레이하는 방식 그대로. 이전에는 바로 위의 일반 행에 붙였다). 선택지나 조건이 다시 선택지 · 조건으로 이어지면 그 행은 노드로도 한 번 더 나온다: `text` · `effects` 없이 `choices` / `conditions` 만 가진 노드이고, 앞선 선택지의 `next` 가 그 노드의 id 다. 어느 행도 가리키지 않는 Choice · Condition 은 문서에 나오지 않는다. 필드와 뜻은 v1 그대로다.

```jsonc
{
  "id": "E1_001",
  "type": "Dialogue",            // 프로젝트의 dialogueTypes 이름 그대로
  "character": "Mina",           // Dialogue/Narration 계열
  "text": "Hello",               // {Input1} 참조는 치환됨
  "label": "Pick",               // Branch 타입만
  "prompt": "Your name?",        // UserInput 타입만
  "inputSlot": 1, "inputVariable": "input_1",   // UserInput 타입만
  "effects":    [ { "variable": "Affection", "operator": "+=", "value": 1 } ],
  "choices":    [ { "text": "Go left", "next": ["E1_005"], "effects": [...], "translations": {...} } ],
  "conditions": [ { "logic": "AND", "conditions": [ { "variable": "Affection", "operator": ">=", "value": 3 } ], "next": ["E1_010"] },
                  { "logic": "ELSE", "conditions": [], "next": ["E1_020"] } ],
  "next": ["E1_002"],            // choices/conditions 가 있으면 생략 (분기가 next 를 대체)
  "dependents": [ { "character": "Mina", "text": "...", "type": "Dialogue", "effects": [...] } ],
  "translations": { "ko": "안녕" }   // locale → 번역문 (line 만)
}
```

### 실행 의미론 (런타임이 지켜야 할 것)

1. `variables[].initial` 로 상태를 초기화한다.
2. 노드에 진입하면 `text` 를 표시하고(Branch 의 `label` 은 이름이지 대사가 아니다 — 표시하지 않는다) `effects` 를 순서대로 적용한다 (`+=`, `-=`, `=`). `{ "raw": "..." }` 효과는 파싱 실패분이며 무시하고 경고한다.
3. `dependents` 를 순서대로 표시한다 (각자 `effects` 적용). 앱의 시뮬레이터 · 엔딩 분석 · 몬테카를로도 2026-12-13 부터 같은 규칙이다(`flow-rule.ts dependentRows`).
4. 다음 노드 결정:
   - `choices` 가 있으면 플레이어 선택 → 해당 `effects` 적용 → `next`.
   - `conditions` 가 있으면 위에서부터 평가. `logic: AND` 는 전부, `OR` 는 하나, `ELSE` 는 앞선 그룹이 전부 거짓일 때 참. 첫 참 그룹의 `next`. `raw` 가 있는 그룹은 파싱 실패분.
   - 아니면 `next`.
5. `next` 원소: 노드 id, 다른 시트의 노드 id, 시트 **이름**(해당 시트 첫 노드로 점프), 또는 `"END"`.
6. `translations[locale]` 이 있으면 `text` 대신 사용. 없으면 원문.

### 조건 값 타입

`value` 는 number / boolean / string. 변수 선언 타입과 어긋나는 비교는 Branchy 검증 패널이 `variable_type_mismatch` 로 막지만, 임포터도 방어적으로 처리한다 (number 변수 vs string 값 → 문자열 비교로 폴백).

## 받는 방법

### Export API (T5, 2026-10-23)

```
GET https://api.branchystudio.com/api/export/projects/<projectId>/engine.json
Authorization: Bearer brk_…            # Settings → API tokens 에서 발급 (scope export:read)
```

| 쿼리 | 의미 |
|---|---|
| `sheets=id1,id2` | 해당 시트 DB id 만 (프로젝트 순서 유지) |
| `locales=ko,en` | `translations` / `project.locales` 를 이 로케일로 제한 |
| `translations=0` | 번역 전부 제외 (`project.locales: []`) |

| 응답 | 조건 |
|---|---|
| 200 + JSON | 성공. `ETag` 는 `exportedAt` 을 뺀 본문의 안정 해시 — CI 는 `If-None-Match` 로 재요청 |
| 304 | `If-None-Match` 가 현재 ETag 와 일치 |
| 401 `invalid_token` | 토큰 불량·폐기·만료 (세션도 없을 때 401 `Unauthorized`) |
| 403 `insufficient_scope` / `Access denied` | export:read 없음 / 비회원 또는 접근 검사 시 프로젝트가 없거나 휴지통에 있음 |
| 404 | 접근 검사를 통과한 뒤 다시 조회할 때 활성 프로젝트가 사라진 경우 |
| 429 `rate_limit_exceeded` | 사용자당 60초에 3회. `Retry-After` 헤더(초)를 우선하고, 없으면 본문의 `retryAfterSeconds`를 참고한다. |

CI 예시:

```bash
curl -sS -H "Authorization: Bearer $BRANCHY_TOKEN" \
  -H "If-None-Match: $(cat .branchy.etag 2>/dev/null)" -D headers.txt \
  "https://api.branchystudio.com/api/export/projects/$PROJECT/engine.json" -o Assets/Dialogue/script.branchy.json
grep -i '^etag:' headers.txt | cut -d' ' -f2 > .branchy.etag
```

브라우저 세션으로도 같은 URL 을 열 수 있다 (토큰 없이 로그인 쿠키).

### 패널 (T9, 2026-10-23)
- Export 패널 → Engine 탭 → **"Download .branchy (schema v1)"** — 프로젝트 전체 v1 문서를 `<프로젝트명>.branchy` 로 저장. Unity 프로젝트의 `Assets/` 에 드롭하면 ScriptedImporter 가 바로 `BranchyScript` 에셋을 만든다. 위쪽 Copy/Download 는 기존처럼 현재 스코프(시트/폴더)의 노드 배열.

## 런타임 의미론 (2026-10-24)

조건·효과가 *플레이 시점에* 어떻게 해석되는지는 `shared/scenario-runtime.ts` 가 단일 출처다. Unity 패키지의 `Runtime/BranchyVariables.cs` 와 1:1 로 맞춰져 있고 `tests/scenario-runtime.test.ts` 가 그 표를 고정한다. 요약:

- 변수 스토어는 선언(`variables[].initial`)으로 시작하며 미선언 변수는 0 으로 읽힌다.
- 효과 `+=` / `-=` 는 숫자 변환 후 가감(bool 변수는 bool 유지), `=` 는 대입(bool 변수는 `≠ 0`). `raw` 효과는 건너뛴다.
- 조건 단항: 한쪽이 bool 이면 bool 비교(`==`/`!=` 만), 양쪽이 숫자면 숫자 비교(`==` 는 1e-9 허용), 아니면 문자열 ordinal 비교. **우변은 항상 리터럴**이다.
- 그룹: AND = 전부, OR = 하나, ELSE = 앞선 분기가 전부 false 일 때. 빈 AND = true, 빈 OR = false, `raw` 만 있는 그룹은 빈 그룹.
- Branch 아래 Condition 자식은 **첫 번째 true 분기** 하나만 진행한다.

브라우저의 시뮬레이터, Analytics 엔딩 집계, 몬테카를로 QA 가 전부 같은 모듈을 호출하므로 "시뮬레이터에서 본 결과 = 엔진 결과" 다. 전체 설계와 벤치마크는 `docs/2026-10-24_SCALE_AND_RUNTIME_PARITY.md`.
