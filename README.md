# ЛР10 — CI/CD (Jenkins + Docker + Kubernetes)

Вариант 6: продажа билетов. Продолжение ЛР9, сдаётся отдельно.

Pipeline:
`Checkout → Restore → Build → Test → Package → Deploy`

## Содержимое

| Файл | Назначение |
|------|------------|
| `Jenkinsfile` | описание Pipeline |
| `Server/Dockerfile` | образ сервера (из ЛР8) |
| `k8s/*` | Deployment / Service / ConfigMap (из ЛР9) |
| Клиент `25–28` | health, нагрузка, авто-демо сдачи |

## Клиент для сдачи ЛР8–10

```
cd Client
$env:SERVER_URL="http://localhost:8080"
dotnet run -- "Client 1"
```

| Пункт | Что показывает |
|-------|----------------|
| **25** | Health: APP_MODE, CI_BUILD, DB (ЛР8/9/10) |
| **26** | Нагрузка GetEvents (N запросов) |
| **27** | Нагрузка Propose |
| **28** | Авто-демо: health + билеты + кластер + Pub/Sub + load |

Для Docker (ЛР8): `docker compose up` → клиент на 8080.  
Для Kubernetes (ЛР9): `kubectl port-forward service/tickets-server 8080:8080` → клиент.

## Подготовка Git

В корне `лаб 10` уже должен быть git (или создай):

```
cd "лаб 10"
git init
git add .
git commit -m "ЛР10: CI/CD Jenkins Pipeline"
```

Можно работать с **локальным** репозиторием (file://) или запушить на GitHub.

## Инструменты

```
dotnet --version
git --version
docker --version
kubectl version --client
```

Jenkins: http://localhost:8080 (типичный порт; если занят — смотри свой).

## Настройка Jenkins Job

1. New Item → **Pipeline** → имя `TICKETS-CICD`  
2. Pipeline → **Pipeline script from SCM**  
3. SCM = Git, Repository URL = путь к репо (или GitHub)  
4. Branch = `*/main` или `*/master`  
5. Script Path = `Jenkinsfile`  
6. (опционально) Build Triggers → Poll SCM: `H/2 * * * *`  
7. Build Now

### Важно для Windows-службы Jenkins

Учётная запись службы должна видеть в PATH: `dotnet`, `docker`, `kubectl`, `git`.  
Docker Desktop должен быть запущен. Kubernetes context = `docker-desktop`.

Проверка из «Execute Windows batch command» в отдельном freestyle job:
```
dotnet --version
docker info
kubectl get nodes
```

## Этапы Jenkinsfile

| Stage | Команда |
|-------|---------|
| Checkout | `checkout scm` |
| Restore | `dotnet restore DistributedSystem.Lab10.sln` |
| Build | `dotnet build ... -c Release` |
| Test | `dotnet test ...` (+ trx) |
| Package | `docker build -t tickets-server:%BUILD_NUMBER%` |
| Deploy | `kubectl set image` + `rollout status` + `CI_BUILD` |

Если Test упал → Package и Deploy **не** запускаются.

## Эксперимент: ошибка теста

Временно в любом тесте: `Assert.True(false);` → commit → Build Now → Failed на Test.  
Потом убрать и снова Success.

## Эксперимент: ошибка Deploy

В Jenkinsfile временно: `deployment/WRONG` → Failed на Deploy.  
Вернуть `tickets-server`.

## Проверка после Deploy

```
kubectl get pods -l app=tickets-server
kubectl logs -l app=tickets-server --tail=20
```

В логе: `CI_BUILD=<номер сборки>`.  
Клиент → **25** Health → поле `ciBuild`.

## Тесты локально

```
dotnet test
```
