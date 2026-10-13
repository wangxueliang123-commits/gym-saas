namespace Gym.Shared;

public static class Paging
{
    public static (int Page, int PageSize) Normalize(int page, int pageSize)
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 20;
        if (pageSize > 100)
            pageSize = 100;
        return (page, pageSize);
    }
}
