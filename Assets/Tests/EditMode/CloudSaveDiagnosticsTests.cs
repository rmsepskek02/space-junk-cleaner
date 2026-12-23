using System;
using NUnit.Framework;
using UnityEngine.Networking;

namespace SpaceJunkCleaner.Tests
{
    /// <summary>클라우드 저장 동기화 실패 로그(12-23 조사). 실패 단계와 응답 정보가 남고 URL은 남지 않는다.</summary>
    internal sealed class CloudSaveDiagnosticsTests
    {
        [Test]
        public void DescribeHasCodeAndResultWithoutUrl()
        {
            using var request = UnityWebRequest.Get("https://cloud-save.services.api.unity.com/v1/data/projects/p/players/secret-player/items");
            string text = CleanupCloudSave.Describe(request);
            StringAssert.Contains("0", text);
            StringAssert.Contains(request.result.ToString(), text);
            StringAssert.DoesNotContain("secret-player", text);
            StringAssert.DoesNotContain("https://", text);
        }

        [Test]
        public void SyncFailureKeepsMessageInDebugBuilds()
        {
            var error = new InvalidOperationException("Cloud Save read failed (401, ProtocolError, HTTP/1.1 401 Unauthorized).");
            string text = CleanupPrototype.SyncFailure("Automatic cloud backup failed", error);
            StringAssert.StartsWith("Automatic cloud backup failed (InvalidOperationException", text);
            // 에디터는 개발 빌드로 취급되어 메시지까지 남는다.
            StringAssert.Contains("401", text);
        }
    }
}
