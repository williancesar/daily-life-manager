# Daily Life Manager

An intelligent AI-powered task management system that automatically generates personalized daily todo lists by analyzing your Gmail, Google Calendar, and notes using Claude AI and Semantic Kernel.

## 🚀 Features

- **AI-Powered Task Generation**: Uses Anthropic Claude 3.5 Sonnet to intelligently analyze your emails and calendar
- **Multi-Source Integration**: Gmail, Google Calendar, and Todoist
- **Intelligent Prioritization**: Multi-factor scoring system with deadline urgency, sender priority, and calendar conflicts
- **Semantic Memory**: Learns from your patterns using pgvector for personalized recommendations
- **Scheduled Automation**: Hangfire-based scheduling with per-user customizable times
- **OAuth 2.0 Security**: Secure authentication with PKCE for all integrations
- **Production Ready**: Comprehensive health checks, resilience patterns (Polly), and structured logging

## 📋 Table of Contents

- [Architecture](#architecture)
- [Prerequisites](#prerequisites)
- [Quick Start](#quick-start)
- [Configuration](#configuration)
- [Testing](#testing)
- [Deployment](#deployment)
- [Documentation](#documentation)

## 🏗️ Architecture

### Technology Stack

- **.NET 9.0**: Latest LTS framework
- **Anthropic Claude 3.5 Sonnet**: AI reasoning and task extraction
- **Semantic Kernel 1.66.0**: AI orchestration framework
- **PostgreSQL + pgvector**: Database with vector similarity search
- **Redis**: Distributed cache and Hangfire job storage
- **Hangfire**: Background job scheduling
- **Entity Framework Core 9.0**: ORM with migrations
- **Serilog**: Structured logging
- **Polly 8.4**: Resilience and transient fault handling

### Project Structure

```
DailyLifeManager/
├── src/
│   ├── DailyLifeManager.Core/           # Domain models, interfaces, business logic
│   ├── DailyLifeManager.Infrastructure/ # EF Core, repositories, external services
│   ├── DailyLifeManager.Agent/          # AI orchestration, Semantic Kernel plugins
│   ├── DailyLifeManager.Api/            # REST API, OAuth endpoints
│   ├── DailyLifeManager.Scheduler/      # Hangfire worker service
│   └── DailyLifeManager.Shared/         # Shared utilities and constants
├── tests/                               # Unit and integration tests
├── docs/                                # Architecture and API documentation
└── docker-compose.yml                   # Local development infrastructure
```

### Clean Architecture Layers

- **Core**: Domain entities, interfaces, business rules (no dependencies)
- **Infrastructure**: Database access, external API clients, concrete implementations
- **Agent**: AI orchestration, Semantic Kernel integration, plugins
- **API**: REST endpoints, OAuth flows, API controllers
- **Scheduler**: Background jobs, recurring task execution

## 📦 Prerequisites

- [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for PostgreSQL and Redis)
- [Git](https://git-scm.com/)
- API Keys:
  - [Anthropic API Key](https://console.anthropic.com/)
  - [OpenAI API Key](https://platform.openai.com/) (for embeddings)
  - [Google OAuth Credentials](https://console.cloud.google.com/)
  - [Todoist OAuth Credentials](https://developer.todoist.com/appconsole.html)

## 🚀 Quick Start

### 1. Clone the Repository

```bash
git clone https://github.com/yourusername/daily-life-manager.git
cd daily-life-manager
```

### 2. Start Infrastructure

```bash
# Start PostgreSQL and Redis
docker-compose up -d

# Verify services are running
docker-compose ps
```

### 3. Configure Secrets

```bash
# Linux/Mac
./scripts/init-secrets.sh

# Windows PowerShell
.\scripts\init-secrets.ps1
```

This will prompt you for:
- Database connection strings
- API keys (Anthropic, OpenAI)
- OAuth credentials (Google, Todoist)
- Encryption key

### 4. Run Database Migrations

```bash
cd src/DailyLifeManager.Infrastructure
dotnet ef database update --context DailyLifeManagerDbContext
```

### 5. Start the Applications

```bash
# Terminal 1: Start API
cd src/DailyLifeManager.Api
dotnet run

# Terminal 2: Start Scheduler
cd src/DailyLifeManager.Scheduler
dotnet run
```

### 6. Verify Setup

```bash
# Check API health
curl http://localhost:5000/health

# Check Scheduler health
curl http://localhost:5001/health
```

## ⚙️ Configuration

### Environment Variables

See [CONFIGURATION.md](./CONFIGURATION.md) for complete configuration guide.

Key variables:
- `ANTHROPIC_API_KEY`: Your Claude API key
- `OPENAI_API_KEY`: OpenAI API key for embeddings
- `DATABASE_CONNECTION_STRING`: PostgreSQL connection
- `REDIS_CONNECTION_STRING`: Redis connection
- `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET`: Google OAuth
- `TODOIST_CLIENT_ID`, `TODOIST_CLIENT_SECRET`: Todoist OAuth
- `ENCRYPTION_KEY`: AES-256 encryption key (base64)

### User Preferences

Each user can customize:
- Daily summary time (default: 5:00 AM)
- Working hours and timezone
- Priority rules (sender priority, keyword boosts)
- Task categories and limits
- Scheduling strategy (FrontLoad, Balanced, EnergyBased, Batched)

Example:
```json
{
  "userId": "...",
  "email": "user@example.com",
  "notificationPreferences": {
    "summary": {
      "enabled": true,
      "time": "07:00"
    }
  },
  "timezone": "America/New_York",
  "workingHours": {
    "startTime": "09:00",
    "endTime": "17:00",
    "schedulingStrategy": "Balanced"
  }
}
```

## 🧪 Testing

### Run All Tests

```bash
dotnet test
```

### Run Specific Test Project

```bash
dotnet test tests/DailyLifeManager.Core.Tests
dotnet test tests/DailyLifeManager.Infrastructure.Tests
dotnet test tests/DailyLifeManager.Agent.Tests
```

### Code Coverage

```bash
dotnet test --collect:"XPlat Code Coverage"
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:**/coverage.cobertura.xml -targetdir:coverage-report
```

See [TESTING.md](./TESTING.md) for complete testing guide.

## 🚢 Deployment

### Docker Compose (Development)

```bash
docker-compose up -d
```

### Production Deployment

See [docs/deployment/](./docs/deployment/) for:
- Azure App Service deployment
- AWS ECS deployment
- Kubernetes deployment

## 📚 Documentation

- **[CONFIGURATION.md](./CONFIGURATION.md)**: Complete configuration guide
- **[TESTING.md](./TESTING.md)**: Testing strategy and guidelines
- **[docs/architecture/](./docs/architecture/)**: Architecture decisions and diagrams
  - [Hangfire Scheduler Architecture](./docs/architecture/hangfire-scheduler-architecture.md)
  - [OAuth 2.0 Architecture](./docs/architecture/OAUTH_ARCHITECTURE.md)
  - [Task Prioritization Architecture](./docs/architecture/task-prioritization-architecture.md)
- **[docs/api/](./docs/api/)**: API documentation (coming soon)

## 🎯 How It Works

1. **OAuth Authentication**: User authenticates with Google and Todoist via OAuth 2.0
2. **Scheduled Execution**: Hangfire triggers daily job at user-configured time
3. **Data Collection**: 
   - Fetches unread/important emails from Gmail
   - Retrieves today's calendar events
   - Loads user preferences and semantic memory patterns
4. **AI Analysis**: Claude analyzes emails and calendar to extract actionable tasks
5. **Prioritization**: Multi-factor scoring system ranks tasks by:
   - Deadline urgency
   - Email sender priority
   - Keyword matching
   - Calendar conflicts
   - Historical patterns
6. **Scheduling**: Selected strategy (FrontLoad/Balanced/EnergyBased/Batched) determines task order
7. **Task Creation**: Tasks created in Todoist with priorities and due dates
8. **Memory Storage**: Execution patterns stored for future personalization

## 🤝 Contributing

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/amazing-feature`)
3. Commit your changes (`git commit -m 'Add amazing feature'`)
4. Push to the branch (`git push origin feature/amazing-feature`)
5. Open a Pull Request

## 📄 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

## 🙏 Acknowledgments

- [Anthropic](https://anthropic.com/) for Claude API
- [Microsoft Semantic Kernel](https://github.com/microsoft/semantic-kernel)
- [Hangfire](https://www.hangfire.io/)
- AI Todo Manager Guide inspiration

## 📞 Support

- Documentation: [docs/](./docs/)
- Issues: [GitHub Issues](https://github.com/yourusername/daily-life-manager/issues)

---

Built with ❤️ using .NET 9.0, Claude AI, and Semantic Kernel
