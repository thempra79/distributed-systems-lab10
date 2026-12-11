using Xunit;

namespace Tests;

public class Lab10Tests
{
    [Fact]
    public void Jenkinsfile_Exists_WithAllStages()
    {
        string root = FindLabRoot();
        string path = Path.Combine(root, "Jenkinsfile");

       // Assert.True(File.Exists(path));
Assert.True(false);
        string text = File.ReadAllText(path);
//git add Tests\Lab10Tests.cs
//git commit -m "demo: restore tests"
//git push
        Assert.Contains("stage('Checkout')", text);
        Assert.Contains("stage('Restore')", text);
        Assert.Contains("stage('Build')", text);
        Assert.Contains("stage('Test')", text);
        Assert.Contains("stage('Package')", text);
        Assert.Contains("stage('Deploy')", text);

        Assert.Contains("dotnet restore", text);
        Assert.Contains("dotnet build", text);
        Assert.Contains("dotnet test", text);
        Assert.Contains("docker build", text);
        Assert.Contains("kubectl set image", text);
        Assert.Contains("kubectl rollout status", text);
        Assert.Contains("BUILD_NUMBER", text);
    }

    [Fact]
    public void Dockerfile_ExistsForPackage()
    {
        string root = FindLabRoot();
        Assert.True(File.Exists(Path.Combine(root, "Server", "Dockerfile")));
    }

    [Fact]
    public void K8sDeployment_NamedTicketsServer()
    {
        string text = File.ReadAllText(Path.Combine(FindLabRoot(), "k8s", "deployment.yaml"));
        Assert.Contains("name: tickets-server", text);
        Assert.Contains("name: server", text);
    }

    static string FindLabRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Jenkinsfile")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }
}

