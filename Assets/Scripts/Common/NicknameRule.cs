// 닉네임 변경 입력을 서버에 보내기 전에 거른다. 최종 판정은 서버다 (서버 account.proto NicknameChangeReq)
public static class NicknameRule
{
    public const int MinLength = 2;
    public const int MaxLength = 10;
    // 모든 새 계정의 기본 닉네임이라 바꿀 닉네임으로는 쓸 수 없다. 붙여 쓴 것도 서버가 거절한다
    public const string DefaultNickname = "익명의 슬라임";
    private static readonly string DefaultNicknameJoined = DefaultNickname.Replace(" ", "");

    public static bool IsValid(string nickname)
    {
        if (string.IsNullOrEmpty(nickname) || nickname.Length < MinLength || nickname.Length > MaxLength)
            return false;

        if (nickname == DefaultNickname || nickname == DefaultNicknameJoined)
            return false;

        foreach (char c in nickname)
        {
            if (!IsAllowed(c))
                return false;
        }

        return true;
    }

    // 한글 완성형, 영문, 숫자만
    private static bool IsAllowed(char c)
    {
        return (c >= '가' && c <= '힣') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
    }
}
