namespace Application;

public class BranchService(IBranchStore store)
{
    public Task<Branch> CreateAsync(CreateBranch request)
    {
        var name = Check.Required(request.Name, "Branch name");
        if (request.Code is null or < 1 or > 999)
            throw Check.Invalid("Branch code must be from 1 to 999.");
        return store.AddAsync(name, request.Code.Value);
    }

    public Task<List<Branch>> ListAsync() => store.ListAsync();
}