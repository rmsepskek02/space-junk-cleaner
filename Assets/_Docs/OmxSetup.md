# 다른 PC에서 OMX 사용하기

Git에서 main을 받은 뒤 이 프로젝트를 Linux 환경에서 연다. Windows PC에서는 해당 PC의 WSL 2 Ubuntu를 사용한다. Unity Editor는 Windows에서 같은 프로젝트를 열 수 있다.

## 프로젝트 설정

Linux 환경에서 Git, Node.js 20 이상, npm, Codex CLI를 사용할 수 있어야 한다. OMX 팀 모드를 사용할 경우 tmux도 준비한다. 프로젝트 루트에서 다음을 실행한다.

~~~bash
bash Tools/setup-omx.sh
~~~

스크립트는 OMX 0.22.62를 현재 Linux 사용자의 ~/.local에 설치한다. 프로젝트 범위에서 AGENTS.md의 기존 규칙을 보존하면서 버전에 맞게 OMX 관리 섹션을 병합하고, 각 PC에 맞는 설정과 후크를 생성한 뒤 omx doctor를 실행한다.

## 실행

~~~bash
export PATH="$HOME/.local/bin:$PATH"
codex login status
omx
~~~

Codex CLI 로그인이 필요하면 같은 Linux 사용자 셸에서 공식 로그인 흐름을 완료한다.

## Git에 공유하는 범위

- AGENTS.md의 프로젝트 규칙과 OMX 관리 섹션은 Git으로 공유한다. 생성된 에이전트·스킬·프롬프트는 이 절차로 각 PC에서 준비한다.
- OMX 관리 섹션의 모델 표는 각 PC의 Codex 설정(`config.toml`)에서 생성된다. PC마다 Codex 모델 설정을 같게 맞춰 설치 뒤 AGENTS.md에 변경이 생기지 않게 한다. 설정이 달라 모델 표만 바뀌었다면 그 변경은 커밋하지 않는다.
- 프로젝트 규칙(AGENTS.md 1~6번)은 OMX 관리 섹션 바깥에 있어 설치를 다시 실행해도 유지된다. 6번 규칙에 따라 프로젝트 규칙이 OMX 섹션보다 우선한다.
- .codex/config.toml, .codex/hooks.json, .omx 실행 상태와 인증 정보는 개인 설정으로 유지한다. WSL 배포판 경로, 드라이브 설정과 Unity 캐시 경로 역시 각 PC에서 관리한다.
- 이 절차의 대상은 PC의 Linux·WSL 환경이다. Codex Cloud의 별도 CLI 실행은 이 절차에서 검증하지 않았다.
