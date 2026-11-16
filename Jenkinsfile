pipeline {
    agent any

    environment {
        IMAGE_NAME = 'tickets-server'
        DEPLOYMENT = 'tickets-server'
        CONTAINER  = 'server'
    }

    options {
        timestamps()
        disableConcurrentBuilds()
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
                bat 'git rev-parse --short HEAD'
                bat 'git log -1 --oneline'
            }
        }

        stage('Restore') {
            steps {
                bat 'dotnet restore DistributedSystem.Lab10.sln'
            }
        }

        stage('Build') {
            steps {
                bat 'dotnet build DistributedSystem.Lab10.sln --configuration Release --no-restore'
            }
        }

        stage('Test') {
            steps {
                bat 'dotnet test DistributedSystem.Lab10.sln --configuration Release --no-build --logger "trx;LogFileName=lab10.trx"'
            }
            post {
                always {
                    archiveArtifacts artifacts: '**/TestResults/**/*.trx', allowEmptyArchive: true
                }
            }
        }

        stage('Package') {
            steps {
                bat "docker build -f Server/Dockerfile -t %IMAGE_NAME%:%BUILD_NUMBER% -t %IMAGE_NAME%:latest ."
                bat "docker images %IMAGE_NAME%"
            }
        }

        stage('Deploy') {
            steps {
                bat "kubectl set image deployment/%DEPLOYMENT% %CONTAINER%=%IMAGE_NAME%:%BUILD_NUMBER%"
                bat "kubectl rollout status deployment/%DEPLOYMENT% --timeout=180s"
                bat "kubectl get deployments"
                bat "kubectl get pods -l app=%DEPLOYMENT%"
                bat "kubectl set env deployment/%DEPLOYMENT% CI_BUILD=%BUILD_NUMBER% --overwrite"
            }
        }
    }

    post {
        success {
            echo "Pipeline SUCCESS: image ${IMAGE_NAME}:${BUILD_NUMBER} deployed"
        }
        failure {
            echo "Pipeline FAILED — Package/Deploy не должны выполняться после ошибки Test"
        }
    }
}
