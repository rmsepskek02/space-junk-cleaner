using System.Runtime.CompilerServices;

// 게임 클래스는 internal로 두고 테스트 어셈블리에만 공개한다(기술서 9. 검증).
[assembly: InternalsVisibleTo("SpaceJunkCleaner.Tests.EditMode")]
[assembly: InternalsVisibleTo("SpaceJunkCleaner.Tests.PlayMode")]
