using Server;
using Server.BusinessLogic;
using Server.Consensus;
using Server.Database;
using Server.PubSub;
using Shared;
using Xunit;

namespace Tests;

[Collection("EnvConfig")]
public class Lab9Tests
{
    [Fact]
    public void AppMode_FromEnvironment()
    {
        Environment.SetEnvironmentVariable("APP_MODE", "kubernetes");
        AppSettings.Load();
        Assert.Equal("kubernetes", AppSettings.AppMode);
        Environment.SetEnvironmentVariable("APP_MODE", null);
        AppSettings.Load();
        Assert.Equal("default", AppSettings.AppMode);
    }

    [Fact]
    public async Task InvalidRequest_StillHandled()
    {
        Environment.SetEnvironmentVariable("SQL_USER", null);
        Environment.SetEnvironmentVariable("SQL_PASSWORD", null);
        DbConfig.Init();
        var rm = new ReplicaManager();
        rm.Primary.Available = false;
        rm.Replica.Available = false;
        var service = new TicketService(rm, new PubSubSetup(), new Cluster(5), 5);
        var handler = new RequestHandler(service);
        var r = await handler.ProcessAsync(new RequestMessage { Operation = "BadOp", ClientId = "T" });
        Assert.False(r.Success);
    }

    [Fact]
    public void K8sManifests_Exist()
    {
        string root = FindLabRoot();
        Assert.True(File.Exists(Path.Combine(root, "k8s", "deployment.yaml")));
        Assert.True(File.Exists(Path.Combine(root, "k8s", "service.yaml")));
        Assert.True(File.Exists(Path.Combine(root, "k8s", "configmap.yaml")));
    }

    [Fact]
    public void Deployment_HasReplicasAndLabels()
    {
        string text = File.ReadAllText(Path.Combine(FindLabRoot(), "k8s", "deployment.yaml"));
        Assert.Contains("kind: Deployment", text);
        Assert.Contains("tickets-server", text);
        Assert.Contains("replicas:", text);
        Assert.Contains("app: tickets-server", text);
        Assert.Contains("imagePullPolicy: IfNotPresent", text);
        Assert.Contains("configMapKeyRef", text);
        Assert.Contains("APP_MODE", text);
    }

    [Fact]
    public void Service_SelectorMatchesDeployment()
    {
        string svc = File.ReadAllText(Path.Combine(FindLabRoot(), "k8s", "service.yaml"));
        string dep = File.ReadAllText(Path.Combine(FindLabRoot(), "k8s", "deployment.yaml"));
        Assert.Contains("kind: Service", svc);
        Assert.Contains("app: tickets-server", svc);
        Assert.Contains("app: tickets-server", dep);
        Assert.Contains("targetPort: 8080", svc);
    }

    [Fact]
    public void ConfigMap_HasAppMode()
    {
        string text = File.ReadAllText(Path.Combine(FindLabRoot(), "k8s", "configmap.yaml"));
        Assert.Contains("kind: ConfigMap", text);
        Assert.Contains("APP_MODE: \"kubernetes\"", text);
    }

    static string FindLabRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "k8s")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
    }
}
