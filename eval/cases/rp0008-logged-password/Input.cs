namespace Shop;

public class SignInService(ILogger<SignInService> logger)
{
    public void SignIn(string userName, string password)
    {
        logger.LogInformation("Sign-in for {UserName} with {Password}", userName, password);
    }
}
