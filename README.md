# SampleApiPlatform

A cloud-native microservices platform built with ASP.NET Core and Microsoft Azure.

This project demonstrates the design, implementation, deployment, security, and operation of a distributed application hosted on Azure Container Apps. The platform showcases modern cloud-native development practices including Microsoft Entra ID authentication, Dapr service invocation, event-driven messaging with Azure Service Bus, Azure SQL integration, Managed Identity, Azure Key Vault, centralized configuration with Azure App Configuration, and automated CI/CD pipelines.

## Project Highlights

✅ Developed a distributed microservices platform on Microsoft Azure

✅ Implemented a dedicated authentication microservice (SampleAuthApi) using Microsoft Entra ID, OAuth 2.0, OpenID Connect, and JWT tokens

✅ Separated authentication, business logic, and data access into independent services

✅ Secured Azure SQL database access using Managed Identity

✅ Implemented synchronous service-to-service communication using Dapr Service Invocation

✅ Added an event-driven command path using Azure Service Bus queues for write operations (Add, Update, Delete)

✅ Designed idempotent message processing with atomic commits, unique constraints, retries, and Dead Letter Queue handling

✅ Centralized shared configuration across services using Azure App Configuration

✅ Integrated Azure Key Vault for secure secret management

✅ Automated build, test, deployment, and database migrations using Azure DevOps

✅ Containerized services using Docker and hosted them in Azure Container Apps

✅ Designed and deployed a secure end-to-end cloud-native architecture

---

## Documentation

Detailed implementation and deployment documentation is available in the project documentation:

- docs/Container.pdf – Azure architecture, Azure Container Apps, Dapr configuration, Azure Service Bus messaging, Managed Identity setup, Azure SQL integration, Microsoft Entra ID authentication, Azure Key Vault integration, Azure App Configuration, CI/CD pipelines, and deployment walkthroughs.

The documentation describes the complete journey from local development through containerization, deployment, authentication, security configuration, asynchronous messaging, and production hosting in Azure.

---

## Solution Architecture

```text
                 ┌─────────────────────┐
                 │  Client Application │
                 │ (Angular / Browser) │
                 └──────────┬──────────┘
                            │
                            │ OAuth 2.0 / OpenID Connect
                            ▼

               ┌─────────────────────────┐
               │      SampleAuthApi      │
               │ Authentication Service  │
               └──────────┬──────────────┘
                          │
                          │ JWT Access Token
                          ▼

               ┌─────────────────────────┐
               │      SampleAppApi       │
               │ Business API Gateway    │
               └──────┬──────────┬───────┘
                      │          │

        Queries       │          │ Commands (Add/Update/Delete)
   (GetAll/GetById)   │          │ → returns HTTP 202 + MessageId
                      ▼          ▼

   ┌──────────────────────┐  ┌──────────────────────────┐
   │  Dapr Service        │  │   Azure Service Bus      │
   │  Invocation          │  │   Command Queue          │
   └──────────┬───────────┘  └────────────┬─────────────┘
              │                           │
              ▼                           ▼

               ┌─────────────────────────┐
               │   SampleDataAccessApi   │
               │     Data Service        │
               └──────────┬──────────────┘
                          │
                          ▼

                  Azure SQL Database
                (Movies + BusRequests)
```

Clients poll the `BusRequests` table (via the query path) using the returned `MessageId` until the status changes from `Pending` to `Completed` or `Failed`.

## Architecture Decisions

### Authentication Boundary

Authentication responsibilities are isolated in the SampleAuthApi microservice.

Responsibilities include:

- User authentication
- Microsoft Entra ID integration
- OAuth 2.0 and OpenID Connect flows
- JWT token issuance
- JWT token validation

This separation follows the Single Responsibility Principle and creates a clear security boundary between authentication and business logic.

### Business Layer

SampleAppApi acts as the public business API of the platform.

Responsibilities include:

- Processing business requests
- Authorization enforcement
- Business workflows
- Service orchestration
- Communication with internal services through Dapr
- Publishing commands to Azure Service Bus

### Synchronous vs. Asynchronous Communication

The platform deliberately splits read and write traffic based on their characteristics:

| Operation | Type | Transport | Rationale |
|------------|------|------------|------------|
| GetAll, GetById | Query | HTTP / Dapr | Requires immediate response; avoids queue and correlation overhead |
| Add, Update, Delete | Command | Azure Service Bus | Fire-and-forget producer semantics; decouples producer and consumer |

Queries remain synchronous because routing reads through a queue adds complexity without meaningful benefits. Commands go through Azure Service Bus so the producer can respond immediately with `202 Accepted`.

### Internal Service Communication

The platform uses Dapr Service Invocation for synchronous communication between internal services.

Benefits:

- Service discovery
- Retry capabilities
- Circuit breakers
- Resiliency
- Reduced infrastructure coupling
- Simplified service communication

Both transport implementations satisfy the same `IDataAccessClient` abstraction and are registered as keyed services:

```csharp
builder.Services.AddKeyedScoped<IDataAccessClient, DataAccessClientDapr>("dapr");
builder.Services.AddKeyedScoped<IDataAccessClient, DataAccessClientBus>("bus");
```

```csharp
public MoviesController([FromKeyedServices("dapr")] IDataAccessClient client)
{
}

public MoviesBusController([FromKeyedServices("bus")] IDataAccessClient client)
{
}
```

## Event-Driven Command Processing

Write operations follow a Publish/Subscribe style event-driven flow rather than direct service calls:

1. `SampleAppApi` generates a `MessageId` (GUID), creates a `Pending` request record, publishes a command to Service Bus, and returns `202 Accepted` with the `MessageId`.
2. `SampleDataAccessApi` receives the message through a long-polling background service.
3. On success, the consumer atomically persists the entity and a `BusRequests` audit record.
4. Transient failures trigger retries through Service Bus redelivery.
5. Permanent failures set the request to `Failed` and move the message to the Dead Letter Queue.
6. Clients poll for status using exponential back-off with jitter.

## Idempotency & Exactly-Once Semantics

Azure Service Bus guarantees at-least-once delivery. To prevent duplicate processing:

- **Atomic Commit (Inbox Pattern)** – Domain data and audit records are stored within a single transaction.
- **Unique Index on MessageId** – SQL Server rejects duplicate processing attempts.
- **Duplicate-Key Handling** – Duplicate key exceptions are treated as successful processing.

Together these measures provide effectively-once processing semantics.

## Competing Consumers & Lock Duration

When multiple `SampleDataAccessApi` instances run simultaneously they compete for messages from the same queue.

Configured queue settings:

- **Max Delivery Count = 5**
- **Lock Duration = 30 seconds**
- **Dead Lettering on Expiration = Enabled**

---

## Reliability & Error Handling

| Scenario | Behaviour |
|-----------|------------|
| Success | Entity and audit record committed atomically, message completed |
| Network / DB timeout | Message retried, status remains Pending |
| Validation / Logic error | Status marked Failed and message dead-lettered |
| Max retries exceeded | Status Failed and error logged |
| Shutdown during processing | Lock expires and message is reprocessed |
| Invalid JSON payload | Message discarded to avoid queue blockage |

A dedicated Dead Letter Queue listener ensures request status consistency.

## Database Security

Azure SQL authentication is implemented using Managed Identity.

Benefits:

- Passwordless authentication
- No embedded credentials
- No database secrets in source control
- Azure-native identity-based authentication

## Secret Management

Platform secrets are stored securely in Azure Key Vault and retrieved at runtime.

## Centralized Configuration

Shared application settings are managed through Azure App Configuration rather than duplicated across services.

Benefits:

- Hierarchical key structure (`AzureAd:TenantId`)
- Environment-specific labels (`dev`, `uat`, `prod`)
- Managed Identity authentication
- Hot reload with:

```csharp
app.UseAzureAppConfiguration();
```

## Key Features

### Authentication & Authorization

- Microsoft Entra ID
- OAuth 2.0
- OpenID Connect
- JWT Bearer Authentication
- Token issuance and validation
- Scope-based authorization
- Protected REST APIs

### Cloud Security

- Azure Key Vault
- Managed Identity
- RBAC role assignments
- Secret management
- Environment-specific configuration

### Service-to-Service Communication

- Dapr Service Invocation
- Service Discovery
- Circuit Breakers
- Retry Policies

### Asynchronous Messaging

- Azure Service Bus Queues
- Publish/Subscribe Architecture
- Long Polling Hosted Services
- Idempotent Processing
- Exponential Back-off
- Dead Letter Queue Handling
- At-least-once delivery hardened into effectively-once processing

### Data Layer

- Azure SQL Database
- Entity Framework Core
- Repository Pattern
- Unit of Work Pattern
- EF Migration Bundles

### Platform & Hosting

- Azure Container Apps
- Docker Multi-stage Builds
- Azure Monitor
- Azure Log Analytics
- Bicep Infrastructure as Code

### DevOps

- Azure DevOps Pipelines
- Continuous Integration
- Continuous Deployment
- Automated Testing
- Code Coverage Reporting
- Service Connections
- Variable Groups

## Components

### SampleAuthApi

Authentication and Identity Microservice.

#### Responsibilities

- User authentication
- Microsoft Entra ID integration
- OAuth 2.0 / OpenID Connect
- JWT generation and validation
- Reusable authentication provider

#### Technologies

- ASP.NET Core
- Microsoft Identity Web
- Microsoft Entra ID
- JWT Authentication
- Docker
- Azure Container Apps

---

### SampleAppApi

Public business API and orchestration layer.

#### Responsibilities

- Business endpoints
- Authorization
- Validation
- Service orchestration
- Azure Service Bus publishing
- API gateway functionality

#### Technologies

- ASP.NET Core
- Dapr
- Azure Service Bus SDK
- Azure Key Vault
- Azure App Configuration
- Docker
- Azure Container Apps

---

### SampleDataAccessApi

Internal data access service.

#### Responsibilities

- Azure SQL CRUD operations
- Entity Framework Core access
- Background Service Bus consumption
- Idempotency enforcement
- Audit logging
- Data abstraction

#### Technologies

- ASP.NET Core
- Entity Framework Core
- Azure SQL Database
- Azure Service Bus Receiver
- Managed Identity
- Docker
- Azure Container Apps

---

### SampleSharedModels

Shared NuGet package used by all services.

Contains:

- DTOs (`BusPayloadDTO<T>`)
- Interfaces
- Service contracts
- Result models (`ServiceResult<T>`)
- Enums (`MessageAction`, `MessageStatus`)
- Shared abstractions

This package ensures contract consistency across services.

## Azure Services Used

- Microsoft Entra ID
- Azure Container Apps
- Azure SQL Database
- Azure Service Bus
- Azure Key Vault
- Azure App Configuration
- Azure Monitor
- Azure Log Analytics
- Managed Identity
- Azure DevOps
- Dapr
- Bicep

## Authentication Flow

```text
User
 │
 ▼
SampleAuthApi
 │
 │ Authenticate with Microsoft Entra ID
 ▼
JWT Access Token
 │
 ▼
SampleAppApi
 │
 │ Authorization
 ▼
Business Logic
 │
 ├── Queries ──► Dapr Service Invocation ──► SampleDataAccessApi ──► Azure SQL
 │
 └── Commands ─► Azure Service Bus Queue ─► SampleDataAccessApi ──► Azure SQL
                                    │
                                    └──► BusRequests (status + audit)
```

Protected business endpoints require a valid JWT access token issued by SampleAuthApi.

## Asynchronous Write Flow

```text
Client                SampleAppApi            Service Bus         SampleDataAccessApi      Azure SQL

  │ POST /api/bus/movies │                        │                       │                  │
  │─────────────────────►│ Insert Pending         │                       │                  │
  │                      │────────────────────────┼──────────────────────►│                  │
  │                      │ Publish Command ──────►│                       │                  │
  │◄──── 202 Accepted ───│ MessageId              │                       │                  │
  │                      │                        │ Long Poll Receive ───►│                  │
  │                      │                        │                       │ Validate + Map   │
  │                      │                        │                       │─────────────────►│
  │                      │                        │                       │ Atomic Commit    │
  │                      │                        │◄──── Complete ────────│                  │
  │ GET Status           │                        │                       │                  │
  │─────────────────────►│────────────────────────┼───────────────────────┼─────────────────►│
  │◄──── Success / Fail ─│ Exponential Back-off + Jitter                  │                  │
```

## CI/CD Pipeline

Azure DevOps automates:

1. Dependency restoration
2. Solution build
3. Unit testing
4. Code coverage generation
5. EF Migration Bundle execution
6. Docker image creation
7. Image publishing
8. Azure Container App deployment

Each service can be built and deployed independently.

## Challenges Solved

- Azure Container Apps deployment troubleshooting
- Microsoft Entra ID configuration
- OAuth 2.0 and OpenID Connect integration
- JWT validation
- Service decomposition
- Queue architecture decisions
- Idempotency implementation
- Dead Letter Queue handling
- Exponential back-off design
- Azure Key Vault integration
- Azure App Configuration integration
- Managed Identity RBAC configuration
- Dapr service invocation
- Bicep deployments
- CI/CD automation

## Skills Demonstrated

- C#
- ASP.NET Core
- REST APIs
- Entity Framework Core
- Repository Pattern
- Unit of Work
- Azure Container Apps
- Azure SQL Database
- Azure Service Bus
- Event-Driven Architecture
- Idempotency
- Distributed Systems
- Microservices
- Microsoft Entra ID
- OAuth 2.0
- OpenID Connect
- JWT
- Azure Key Vault
- Azure App Configuration
- Managed Identity
- Dapr
- Docker
- Bicep
- Azure DevOps
- Cloud Security

## Architectural Evolution

The platform originally consisted of:

- SampleAppApi
- SampleDataAccessApi

Evolution:

1. **Authentication Extraction**  
   Authentication responsibilities moved into `SampleAuthApi`.

2. **Synchronous Service Mesh**  
   Dapr replaced direct HTTP communication, providing service discovery, retries, circuit breakers, and observability.

3. **Asynchronous Command Path**  
   Write operations moved to Azure Service Bus while read operations remained synchronous.

4. **Configuration Centralization**  
   Shared configuration moved into Azure App Configuration.

5. **Infrastructure Consolidation**  
   Resource groups were consolidated into `sampleApiPlatform_rg` and infrastructure codified in Bicep.

Resulting architecture:

- SampleAuthApi (Authentication)
- SampleAppApi (Business API / Producer)
- SampleDataAccessApi (Data Access / Consumer)

---

## Purpose

SampleApiPlatform was created as a professional portfolio project to demonstrate practical experience designing, building, securing, deploying, and operating cloud-native applications on Microsoft Azure.

The project combines modern enterprise technologies including Microsoft Entra ID, Azure Container Apps, Dapr, Azure Service Bus, Azure SQL, Managed Identity, Azure Key Vault, Azure App Configuration, and Azure DevOps to showcase real-world cloud architecture and software engineering practices.