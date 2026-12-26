## Build stage
#FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
#ARG BUILD_CONFIGURATION=Release
#WORKDIR /src
#
## Copy everything
#COPY . .
#
## Restore
#RUN dotnet restore "./SampleIdentityApi.csproj"
#
## Build
#RUN dotnet build "./SampleIdentityApi.csproj" -c $BUILD_CONFIGURATION -o /app/build
#
## Publish
#RUN dotnet publish "./SampleIdentityApi.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false
#
## Runtime stage
#FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
#WORKDIR /app
#COPY --from=build /app/publish .
#
#ENV ASPNETCORE_URLS=http://+:8080
#EXPOSE 8080
#
#ENTRYPOINT ["dotnet", "SampleIdentityApi.dll"]
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release

# Set working directory inside the container
WORKDIR /src

# Copy only the csproj first (better caching)
COPY SampleIdentityApi/SampleIdentityApi.csproj SampleIdentityApi/

# Restore dependencies
# RUN dotnet restore "SampleIdentityApi/SampleIdentityApi.csproj" 
# Get all the restore packages from the nuget cache in my local machine
# this solution is only when running in public networks (hotspots)
# also disable running jobs in parallel
#COPY nuget.config .
#RUN dotnet restore "SampleIdentityApi/SampleIdentityApi.csproj" --disable-parallel
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore "SampleIdentityApi/SampleIdentityApi.csproj" --disable-parallel



# Copy the rest of the source code
COPY SampleIdentityApi/ SampleIdentityApi/

# Build
RUN dotnet build "SampleIdentityApi/SampleIdentityApi.csproj" -c $BUILD_CONFIGURATION -o /app/build

# Publish
RUN dotnet publish "SampleIdentityApi/SampleIdentityApi.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "SampleIdentityApi.dll"]
