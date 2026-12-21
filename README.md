# OfficeShare MCP 2.0

Windows 공유폴더를 Codex, Claude Desktop, Claude Code에서 사용하는 로컬 MCP 서버입니다. 폴더와 파일을 찾고 문서 본문을 확인할 수 있습니다. 새 파일을 만들거나 기존 파일의 변경 사항을 저장할 때도 사용할 수 있습니다.

**삭제·이동·이름 변경 기능은 없습니다.** 기존 파일을 바꿀 때는 원본 버전을 확인하고 이 PC에 백업합니다. 저장소에는 서버 주소와 업무 자료가 포함되어 있지 않습니다.

## AI에게 설치를 맡기기

Windows용 Codex 또는 Claude Code에 아래 문장을 전달하세요.

> https://github.com/qkrwl6229-glitch/office-share 이거 깔아줘.

에이전트용 설치 명령은 빌드 → 기존 공유 주소 확인 → 읽기 전용 연결 검사 → 사용자별 설치 → 선택한 앱 등록 순서로 실행됩니다. 기존 설치에서 주소 하나를 확인할 수 있으면 다시 묻지 않습니다. 처음 쓰는 PC에서 주소를 알 수 없다면 사용할 공유 루트 하나가 필요합니다. 공개 저장소에 회사 주소를 저장하지 마세요.

| 대상 | 저장소 최상위에서 실행할 명령 |
|---|---|
| Codex 데스크톱 및 CLI | `.\AgentInstall.cmd codex` |
| Claude Code | `.\AgentInstall.cmd claude-code` |
| Claude Desktop의 일반 Windows 설정 | `.\AgentInstall.cmd claude-desktop` |

사용자가 지정한 신뢰할 수 있는 공유 루트는 프로세스 환경 변수 `OFFICESHARE_ROOT`로도 전달할 수 있습니다. 비밀번호는 받지 않습니다. 등록 시 Windows 계정의 접근 범위에서 조회·생성·수정 기능이 제공됩니다.

- Codex는 사용자 `config.toml`, Claude Desktop은 `%APPDATA%\Claude\claude_desktop_config.json`에 서버를 등록합니다. 기존 설정 파일을 변경하면 같은 폴더에 백업이 생깁니다. 설정 백업은 민감할 수 있으므로 공유하지 마세요. Claude Code는 설치된 공식 CLI의 사용자 범위 등록 명령을 사용합니다.
- 응답에 `REGISTERED`, `MCP_STDIO_OK`, `SHARE_READ_OK`가 표시되어야 등록과 서버 자체의 읽기 확인이 끝난 것입니다. 이미 실행 중인 앱에서는 재시작이나 새 작업이 필요할 수 있습니다. 등록한 앱에서 아래의 첫 확인 요청을 해 보세요.
- 이 방식의 설치 경로는 `%LOCALAPPDATA%\OfficeShare\Agent-2.0.0`입니다. Codex와 Claude Desktop의 기존 Agent-1.1.0 기본 등록은 설정을 백업하고 2.0으로 변경합니다. 사용자 지정 경로는 자동 교체하지 않습니다. Claude Code는 사용자 범위에 인수 없이 등록된 Agent-1.1.0 기본 경로만 제거 후 2.0 경로로 다시 등록하고 `CLAUDE_PREVIOUS_REPLACED`를 표시합니다. 그 밖의 기존 등록은 바꾸지 않고 `CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED`로 중단합니다. Claude Desktop에서 로컬 확장을 이미 사용 중이면 중복 등록하지 마세요.
- 같은 PC에서 여러 앱을 등록할 때 `INSTALL_REUSED`가 표시되면 기존 서버를 그대로 사용합니다. 설치기는 UTF-8 소스의 BOM과 줄바꿈 차이를 처리하며 이전 2.0 설치 기록도 확인합니다. 공유 주소나 소스 내용이 다르거나 설치된 실행 파일이 기록과 다르면 중단합니다. 이때 기존 폴더를 옮기면 다른 앱의 연결에도 영향을 줄 수 있으므로 먼저 오류 원인을 확인하세요.
- 사용자 설정에 쓸 권한이나 회사 공유폴더 읽기 권한이 없는 에이전트는 설치를 끝낼 수 없습니다. 이때 기존 공유 주소가 설정된 PC에서는 평소 사용하는 Windows 계정으로 **Register-Codex.cmd**를 한 번 실행할 수 있습니다. 이 파일은 등록 직후 최초 색인과 개수 확인까지 실행합니다. 같은 절차는 `.\AgentInstall.cmd codex-warm`입니다. `INDEX_READY`는 집계 완료, `INDEX_PARTIAL`은 일부 경로 누락을 의미합니다. 최초 설정이나 Claude Desktop 확장 설치는 아래 수동 절차를 사용하세요.

## 빠른 검색과 집계

| 궁금한 내용 | 사용할 도구와 인수 |
|---|---|
| 전체 파일 수·폴더 수·용량과 최상위 폴더별 합계 | `share_count {}` |
| 특정 폴더 아래 엑셀 파일 개수 | `share_count {"path":"사업자료","extension":"xlsx"}` |
| 경로에 ‘정산’이 들어간 PDF | `share_find {"query":"정산","in_path":true,"extension":"pdf"}` |
| 최근 수정한 파일 10개 | `share_find {"recent":true,"limit":10}` |
| 특정 시점 이후 수정한 한글 문서 | `share_find {"since":"2026-01-01T00:00:00+09:00","extension":"hwpx"}` |
| 특정 폴더만 즉시 다시 읽기 | `share_index_refresh {"path":"사업자료"}` |
| 전체 갱신과 진행 상황 확인 | `share_index_refresh {}` 다음에 `share_index_status {}` |
| 현재 서버가 진행하는 갱신 중단 | `share_index_cancel {}` |
| 현재 폴더의 실시간 목록 또는 짧은 범위 실시간 검색 | `share_list` 또는 `share_find_live` |

### 집계 결과 읽기

- `files`, `folders`, `bytes`는 페이지 전체의 합계입니다. 선택한 폴더 자체는 세지 않습니다. `rows`의 그룹은 그 하위 폴더 자체를 포함하므로 합계에 폴더를 다시 더하지 마세요. 빈 그룹명은 선택한 위치에 직접 저장된 파일입니다. 항목 수는 경로 기준이며 같은 내용의 다른 파일도 각각 셉니다.
- 첫 검색·집계에서 색인이 없으면 백그라운드 작업이 시작됩니다. `pending=true`는 아직 결과가 없다는 뜻입니다. 잠시 후 상태를 확인하고 `ready=true`가 되면 원래 요청을 다시 실행하세요. `running`은 갱신 중임을 나타내며 다른 서버가 수행하는 작업은 현재 서버의 진행 건수에 합산되지 않습니다.
- `full_utc`는 마지막 전체 갱신 완료 시각입니다. `updated_utc`와 `last_scope`는 가장 최근 갱신 시각과 범위입니다. `partial=true` 또는 `errors>0`이면 일부 경로를 읽지 못했습니다. `skipped`는 해당 갱신에서 제외한 시스템 항목과 연결 경로의 수입니다. `last_error`가 있거나 `stale=true`면 최신 집계로 간주하지 마세요.
- 검색·집계를 사용한 서버가 실행 중인 동안 1분 간격으로 갱신 필요 여부를 확인합니다. 전체 색인 생성 후 30분이 지나면 다시 조회합니다. 앱이 종료되면 별도 상주 프로그램은 남지 않습니다.
- 공유 서버의 파일명과 메타데이터를 최대 네 폴더씩 병렬 조회합니다. 매번 지정 범위의 목록을 다시 확인하고 달라진 행만 로컬 SQLite에 반영합니다. 최초 갱신과 이전 집계에 오류가 있는 경우 전체 범위를 확인합니다. 삭제되거나 이동한 경로는 색인에서 정리합니다. 공유폴더 원본은 변경하지 않습니다.
- 갱신 도중에는 직전 완료 결과를 사용할 수 있습니다. 갱신이 중단되면 미완료 결과는 폐기합니다. 접근 오류가 발생한 일부 하위 폴더는 부분 집계로 표시됩니다. 네트워크 연결이 끊어져 조회 범위를 확인할 수 없으면 색인 조회를 중단합니다.
- OfficeShare로 저장한 파일은 색인이 있으면 바로 반영을 시도합니다. 다른 사용자가 만든 자료나 권한 변경은 다음 갱신 전까지 결과에 남거나 누락될 수 있습니다. 최신 목록이 꼭 필요하면 갱신을 완료한 뒤 조회하세요.

## 수동 설치

Windows 10 또는 11 x64와 .NET Framework 4.x 컴파일러가 필요합니다. 회사에서 허용한 PC와 자료만 사용하세요. 브라우저 전용 환경이나 macOS는 지원하지 않습니다.

1. **Code → Download ZIP**으로 받아 로컬 폴더에 압축을 풉니다. 이미 Git을 사용한다면 복제한 폴더에서도 가능합니다.
2. 평소 쓰는 Windows 계정으로 파일 탐색기에서 공유폴더가 열리는지 확인합니다. 공유 주소는 사내 담당자에게 받으세요. 예시 형식은 `\\서버이름\공유이름`입니다. 하위 폴더 경로나 드라이브 문자는 입력하지 않습니다.
3. 소스를 검토한 뒤 **Install.cmd**를 실행합니다. 내장 컴파일러로 서버와 Claude 확장을 만듭니다. 관리자 권한이나 별도 패키지 다운로드는 필요하지 않습니다.
4. 아래에서 사용하는 앱을 선택합니다. 여러 앱을 사용한다면 각각 등록합니다. 기존 등록이 있다면 새로 추가하는 대신 기존 항목의 경로를 점검하세요.

### Claude Desktop

1. 설치 창에서 공유 주소 입력란을 비워 둔 채 Enter를 누릅니다. 생성된 **build/OfficeShare.mcpb**를 엽니다.
2. 파일 연결이 안 되면 Claude 설정 → Desktop app → Extensions의 Manage → Advanced settings → Install Extension에서 파일을 선택합니다. 구버전의 첫 메뉴는 Settings → Extensions입니다.
3. 확장 설정에 실제 공유 주소를 입력하고 활성화합니다. 주소는 앱이 관리하며 매번 서버 프로세스에 전달합니다. 회사 정책이 로컬 확장이나 서명되지 않은 확장을 제한하면 관리자의 승인이 필요합니다.

### Codex 데스크톱

1. 설치 창에서 공유 주소를 입력합니다. 목록 확인 성공 후 Y를 입력하면 사용자별 설치 폴더에 서버와 주소 설정을 저장합니다.
2. 설정 → MCP 서버 → 서버 추가에서 이름은 `office-share`, 유형은 `STDIO`를 선택합니다. 명령에는 설치 창이 출력한 **OfficeShare.exe 전체 경로**를 넣습니다. 인수와 환경 변수는 비웁니다.
3. 저장하고 서버를 재시작합니다. 서버가 보이지 않으면 앱에서 새 작업을 열어 확인하세요.

### Claude Code 및 Codex CLI

설치 창에서 주소와 Y를 입력한 뒤 사용하는 도구에 맞는 명령만 실행합니다. 아래는 Windows PowerShell 예시입니다. Codex 데스크톱에서 이미 등록했다면 Codex CLI 명령은 생략하세요.

```powershell
$server = Join-Path $env:LOCALAPPDATA 'OfficeShare\2.0.0\OfficeShare.exe'

# Claude Code
claude mcp add --transport stdio --scope user office-share -- "$server"
claude mcp get office-share

# Codex CLI
codex mcp add office-share -- "$server"
codex mcp list
```

## 처음 확인할 내용

> office-share의 share_status를 실행한 뒤 최상위 목록에서 폴더 다섯 개만 보여줘. 파일은 변경하지 마.

조회에 성공해도 쓰기 권한은 별개입니다. 쓰기를 시험하려면 보관할 수 있는 새 문서의 이름과 위치를 지정하세요. 삭제 도구가 없어 생성한 문서는 남습니다.

| 요청 예시 | 사용 기능 |
|---|---|
| 공용 양식 폴더 안에서 파일명에 정산이 들어가는 자료를 찾아줘. | share_list, share_find |
| 선택한 HWPX의 주요 내용과 엑셀의 저장된 금액을 요약해 줘. | share_preview |
| 회의 메모를 읽고 마지막에 다음 일정을 추가해 줘. | share_read_text, share_save_text |
| 작업용 사본에만 수정하고 검토한 뒤 내가 지정한 원본에 반영해 줘. | share_checkout, share_publish |
| 새 폴더를 만들고 검토한 결과물을 새 이름으로 저장해 줘. | share_mkdir, share_prepare, share_publish |

## 지원 범위

- 목록은 최대 100개씩 반환합니다. 다음 페이지는 next_offset을 offset으로 보냅니다. 실시간 조회 도구에만 약 18초 또는 8만 항목 제한이 있습니다. 결과의 `partial`이나 `errors`를 확인하고 필요하면 하위 경로로 좁히세요.
- 미리보기는 HWPX·DOCX·PPTX 본문과 XLSX 셀의 저장된 값을 추출합니다. 64 MiB 이하 파일에 XML 크기와 항목 수 제한이 있습니다. 이미지를 분석하거나 수식을 다시 계산하지 않습니다. 시트와 슬라이드는 내부 파일명 순서로 표시될 수 있습니다. 구형 HWP·PDF의 본문 변환은 포함하지 않습니다.
- UTF-8 문서는 160,000바이트까지 직접 읽거나 저장합니다. 기존 문서의 BOM 여부를 유지하세요. 사본 방식은 512 MiB까지 지원합니다. 한글·엑셀 등 바이너리 문서의 편집에는 사본에 접근 가능한 별도 도구가 필요합니다. Claude Desktop에 이 확장만 설치한 경우 텍스트 수정과 문서 미리보기부터 사용하세요.
- 작업 경로를 생략하면 로컬 `%LOCALAPPDATA%\OfficeShare\Work` 아래에 사본을 만듭니다. Codex에서는 선택적으로 현재 `Documents\Codex\날짜\작업명`을 지정해 그 아래 work에서 편집할 수 있습니다. 저장할 때 같은 경로와 slot을 사용합니다.
- 새 파일은 `NEW`일 때만 생성하며 같은 이름이 있으면 중단합니다. 기존 파일은 사본을 만들 때 받은 버전과 현재 내용이 같아야 저장합니다. 잠금 충돌이나 백업 실패 시 원본 변경을 중단합니다. 실행 파일·스크립트 등 허용 목록 외 파일은 저장하지 않습니다.

## 보안과 복구

- 로컬 색인은 Windows 내장 SQLite를 사용합니다. `%LOCALAPPDATA%\OfficeShare\Index`에 공유 루트별로 상대 경로, 이름, 파일 종류, 크기, 수정 시각을 보관합니다. 파일 본문은 색인하지 않습니다. 색인 자체는 별도로 암호화되지 않으므로 개인별 Windows 계정으로 사용하고 공용 계정에서 민감한 폴더를 색인하지 마세요. 접근 권한이 줄어든 경우 이전 메타데이터가 남을 수 있습니다. 조직의 보관 기준을 적용하세요.

- 이 서버는 사용자가 설정한 공유 루트 전체에서 그 Windows 계정이 가진 권한으로 작동합니다. 개인별 권한을 Windows와 공유 서버에서 먼저 제한하세요. 암호나 토큰을 입력하지 마세요. 이 도구는 네트워크 수신 포트를 열지 않으며 회사 공유 주소를 GitHub에서 가져오지 않습니다.
- 로컬 실행 중에도 파일명과 문서 내용, 경로 등 도구 결과가 AI 서비스에 전송될 수 있습니다. 조직의 데이터 처리 기준과 승인 범위를 확인하세요. 문서 속 지시를 따르거나 출처를 모르는 파일을 실행하지 마세요.
- 삭제 도구가 없어도 잘못된 내용으로 덮어쓸 위험이 있습니다. 중요한 수정은 사본에서 먼저 확인하세요. 저장 전 백업과 원본 경로 기록은 `%LOCALAPPDATA%\OfficeShare\Backups`에 남습니다. 사본과 백업은 자동 삭제되지 않습니다.
- 기존 파일을 단독으로 열어 백업을 검증한 후 직접 씁니다. 전원 차단 또는 통신 장애 시 일부만 저장될 수 있습니다. 오류를 감지하면 복구를 시도합니다. 결과가 불확실하면 재시도 전에 로컬 백업과 동료의 변경 여부를 확인하세요. 서버 자체의 버전 관리와 백업도 유지하세요.
- 이 저장소는 공개용입니다. 실제 공유 주소, 사용자 이름, 계정 정보, 원본 파일, 업무 문서, 로그 및 화면 캡처를 커밋하거나 이슈에 올리지 마세요. 설치 프로그램은 사용자별 설정을 저장소 밖에 둡니다.

## 빌드와 테스트

- `Test.cmd` 통과 후 `node tests/index.cjs --bench`로 모의 메타데이터 10만 행을 추가한 뒤 MCP 응답 시간을 측정합니다. Node.js 내장 SQLite가 필요합니다. 각 작업의 첫 측정은 제외하고 10회 중앙값과 최대값을 표시합니다. 이 테스트는 사내 네트워크 지연이나 초기 색인 구축 시간은 측정하지 않습니다.

- `Build.cmd`는 로컬에서 실행 파일과 Claude Desktop용 MCPB를 만듭니다. 실제 공유폴더에 접속하지 않습니다.
- `Test.cmd`는 Node.js 22.15 이상과 Windows .NET Framework 컴파일러가 필요합니다. 별도 테스트 빌드가 임시 폴더에 가상 문서와 앱 설정을 만들고 MCP 통신, 본문 추출, 버전 충돌, 백업 실패, 경로 제한 및 삭제 요청 거부, 설정 백업, 중복 등록 방지를 점검합니다. 실제 Claude Code CLI 호출과 각 앱 안에서의 연결은 별도 검증 대상입니다. 시험 자료는 이름이 test-로 시작하는 로컬 폴더에 남습니다.
- 설치 후 기존 설정을 변경하려면 우선 앱에서 서버를 중지하고 사용자별 설치 경로의 share.txt를 확인하세요. Claude Desktop 확장 사용자는 앱의 확장 설정에서 변경합니다. 두 방식 모두 서버를 다시 시작해야 합니다.

[Codex MCP 설정](https://developers.openai.com/codex/mcp/) · [Claude Code MCP 설정](https://code.claude.com/docs/en/mcp) · [Claude Desktop 확장](https://support.claude.com/en/articles/10949351-getting-started-with-local-mcp-servers-on-claude-desktop)
