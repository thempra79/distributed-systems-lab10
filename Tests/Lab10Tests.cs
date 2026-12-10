using Xunit; // [Fact], Assert

namespace Tests;

/// <summary>
/// Автопроверки именно требований ЛР10 (CI/CD):
/// Jenkinsfile со всеми стадиями, Dockerfile, имена deployment/container.
/// </summary>
public class Lab10Tests
{
    [Fact]
    public void Jenkinsfile_Exists_WithAllStages()
    {
        // Корень ЛР10 — там, где лежит Jenkinsfile
        string root = FindLabRoot();
        string path = Path.Combine(root, "Jenkinsfile");

        // Файл pipeline должен существовать
        Assert.True(File.Exists(path));
    //Assert.True(false); // временно для демо падения Test

        // Читаем содержимое для проверки стадий и команд
        string text = File.ReadAllText(path);

        // Все 6 стадий из задания
        Assert.Contains("stage('Checkout')", text);
        Assert.Contains("stage('Restore')", text);
        Assert.Contains("stage('Build')", text);
        Assert.Contains("stage('Test')", text);
        Assert.Contains("stage('Package')", text);
        Assert.Contains("stage('Deploy')", text);

        // Ключевые команды каждой стадии
        Assert.Contains("dotnet restore", text);          // Restore
        Assert.Contains("dotnet build", text);            // Build
        Assert.Contains("dotnet test", text);             // Test
        Assert.Contains("docker build", text);            // Package
        Assert.Contains("kubectl set image", text);       // Deploy: смена образа
        Assert.Contains("kubectl rollout status", text);  // Deploy: ожидание готовности
        Assert.Contains("BUILD_NUMBER", text);            // тег образа / CI_BUILD
    }

    [Fact]
    public void Dockerfile_ExistsForPackage()
    {
        string root = FindLabRoot();
        // Без Dockerfile стадия Package не соберёт образ
        Assert.True(File.Exists(Path.Combine(root, "Server", "Dockerfile")));
    }

    [Fact]
    public void K8sDeployment_NamedTicketsServer()
    {
        // Deploy stage делает:
        //   kubectl set image deployment/tickets-server server=tickets-server:N
        // Значит в YAML должны совпасть имена deployment и container
        string text = File.ReadAllText(Path.Combine(FindLabRoot(), "k8s", "deployment.yaml"));
        Assert.Contains("name: tickets-server", text); // metadata.name Deployment
        Assert.Contains("name: server", text);         // containers[].name
    }

    /// <summary>
    /// Ищем корень ЛР10 по наличию Jenkinsfile (идем вверх от bin/Debug).
    /// </summary>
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
