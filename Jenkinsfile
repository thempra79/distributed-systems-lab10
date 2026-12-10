// =============================================================================
// ЛР10 — Jenkins Pipeline (CI/CD)
//
// Что делает этот файл:
//   Jenkins читает его и выполняет стадии по порядку.
//   Если любая стадия упала — следующие НЕ выполняются
//   (кроме post, который всегда может отработать).
//
// Порядок стадий (как в задании):
//   Checkout → Restore → Build → Test → Package → Deploy
// =============================================================================

pipeline {                         // начало описания pipeline
    agent any                      // запускать на любом свободном агенте Jenkins

    // Переменные окружения pipeline (доступны как %NAME% в bat и ${NAME} в Groovy)
    environment {
        IMAGE_NAME = 'tickets-server'   // имя Docker-образа сервера
        DEPLOYMENT = 'tickets-server'   // имя Deployment в Kubernetes
        CONTAINER  = 'server'           // имя контейнера внутри Pod (из deployment.yaml)
    }

    options {
        timestamps()                    // печатать время у каждой строки лога
        disableConcurrentBuilds()       // не запускать два pipeline этой job параллельно
    }

    stages {                            // список стадий конвейера

        // ---------------------------------------------------------------------
        // 1) Checkout — взять исходники из Git (SCM, который указан в Job)
        // ---------------------------------------------------------------------
        stage('Checkout') {
            steps {
                checkout scm                            // скачать/обновить код из репозитория
                bat 'git rev-parse --short HEAD'        // показать короткий hash текущего коммита
                bat 'git log -1 --oneline'              // показать последнюю запись git log
            }
        }

        // ---------------------------------------------------------------------
        // 2) Restore — скачать NuGet-зависимости для solution
        // ---------------------------------------------------------------------
        stage('Restore') {
            steps {
                // bat = выполнить команду Windows (cmd)
                bat 'dotnet restore DistributedSystem.Lab10.sln'
            }
        }

        // ---------------------------------------------------------------------
        // 3) Build — собрать solution в Release
        // ---------------------------------------------------------------------
        stage('Build') {
            steps {
                // --no-restore: пакеты уже восстановлены на предыдущей стадии
                bat 'dotnet build DistributedSystem.Lab10.sln --configuration Release --no-restore'
            }
        }

        // ---------------------------------------------------------------------
        // 4) Test — прогнать автотесты; при падении Deploy не должен стартовать
        // ---------------------------------------------------------------------
        stage('Test') {
            steps {
                // --no-build: тестируем уже собранный результат стадии Build
                // --logger trx: сохранить отчёт в формате Visual Studio Test Results
                bat 'dotnet test DistributedSystem.Lab10.sln --configuration Release --no-build --logger "trx;LogFileName=lab10.trx"'
            }
            post {
                always {
                    // always = выполнить и при успехе, и при падении тестов
                    // archiveArtifacts = сохранить файлы в артефактах Jenkins Job
                    // allowEmptyArchive = не падать, если trx-файлов нет
                    archiveArtifacts artifacts: '**/TestResults/**/*.trx', allowEmptyArchive: true
                }
            }
        }

        // ---------------------------------------------------------------------
        // 5) Package — собрать Docker-образ сервера
        // ---------------------------------------------------------------------
        stage('Package') {
            steps {
                // -f Server/Dockerfile — какой Dockerfile использовать
                // -t name:tag — два тега: номер сборки Jenkins и latest
                // . — контекст сборки = корень репозитория ЛР10
                bat "docker build -f Server/Dockerfile -t %IMAGE_NAME%:%BUILD_NUMBER% -t %IMAGE_NAME%:latest ."
                // показать, что образ реально появился локально
                bat "docker images %IMAGE_NAME%"
            }
        }

        // ---------------------------------------------------------------------
        // 6) Deploy — обновить образ в Kubernetes и дождаться готовности
        // ---------------------------------------------------------------------
        stage('Deploy') {
            steps {
                // заменить image у контейнера server в Deployment tickets-server
                // на tickets-server:<номер_сборки>
                bat "kubectl set image deployment/%DEPLOYMENT% %CONTAINER%=%IMAGE_NAME%:%BUILD_NUMBER%"

                // ждать, пока rollout завершится (новые Pod Ready) или таймаут 180 сек
                bat "kubectl rollout status deployment/%DEPLOYMENT% --timeout=180s"

                // диагностика: показать deployments и pod'ы приложения
                bat "kubectl get deployments"
                bat "kubectl get pods -l app=%DEPLOYMENT%"

                // записать номер сборки в env Pod (видно в /health как CiBuild)
                // --overwrite = заменить значение, если переменная уже была
                bat "kubectl set env deployment/%DEPLOYMENT% CI_BUILD=%BUILD_NUMBER% --overwrite"
            }
        }
    }

    // Действия после всех stages (успех или провал)
    post {
        success {
            // BUILD_NUMBER — встроенная переменная Jenkins (номер текущей сборки)
            echo "Pipeline SUCCESS: image ${IMAGE_NAME}:${BUILD_NUMBER} deployed"
        }
        failure {
            // Напоминание для защиты: при ошибке Test стадии Package/Deploy не идут
            echo "Pipeline FAILED — Package/Deploy не должны выполняться после ошибки Test"
        }
    }
}
