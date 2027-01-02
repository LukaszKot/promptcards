import { createWriteStream, mkdirSync } from 'node:fs'
import { readFile } from 'node:fs/promises'
import path from 'node:path'
import { BlobServiceClient } from '@azure/storage-blob'
import {
  GenericContainer,
  Network,
  Wait,
  type StartedNetwork,
  type StartedTestContainer,
} from 'testcontainers'
import { apiPort, blobPort, webOrigin } from './settings.ts'

const root = path.resolve(import.meta.dirname, '../..')
const sqlPassword = 'yourStrong(!)Password'
const database = `Server=sql,1433;Database=promptcards;User Id=sa;Password=${sqlPassword};TrustServerCertificate=True`
const issuer = 'http://issuer:8080/default'
const audience = 'promptcards-api-e2e'
const storageAccount = 'devstoreaccount1'
const storageKey =
  'Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw=='

export default async function startStack() {
  const network = await new Network().start()

  const [api, jobs, sql, issuerContainer, azurite] = await Promise.all([
    buildImage('Api'),
    buildImage('Jobs'),
    startSqlServer(network),
    startIssuer(network),
    startAzurite(network),
  ])
  const [serviceBus] = await Promise.all([
    startServiceBus(network),
    migrate(jobs, network),
    createMediaContainer(azurite),
  ])
  const apiContainer = await startApi(api, network)

  process.env.ISSUER_URL = `http://${issuerContainer.getHost()}:${issuerContainer.getMappedPort(8080)}/default`

  return async () => {
    await apiContainer.stop()
    await serviceBus.stop()
    await Promise.all([azurite.stop(), issuerContainer.stop(), sql.stop()])
    await network.stop()
  }
}

function buildImage(project: 'Api' | 'Jobs') {
  return GenericContainer.fromDockerfile(
    root,
    `src/Hosts/PromptCards.${project}/Dockerfile`,
  ).build(`promptcards-e2e-${project.toLowerCase()}`, { deleteOnExit: false })
}

function startSqlServer(network: StartedNetwork) {
  return new GenericContainer('mcr.microsoft.com/mssql/server:2022-latest')
    .withUser('root')
    .withNetwork(network)
    .withNetworkAliases('sql')
    .withEnvironment({ ACCEPT_EULA: 'Y', MSSQL_SA_PASSWORD: sqlPassword })
    .withWaitStrategy(
      Wait.forSuccessfulCommand(
        `/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P '${sqlPassword}' -Q 'SELECT 1'`,
      ),
    )
    .withStartupTimeout(120_000)
    .start()
}

function startIssuer(network: StartedNetwork) {
  return new GenericContainer('ghcr.io/navikt/mock-oauth2-server:8.0.1')
    .withNetwork(network)
    .withNetworkAliases('issuer')
    .withExposedPorts(8080)
    .withEnvironment({
      JSON_CONFIG: JSON.stringify({
        interactiveLogin: false,
        tokenCallbacks: [
          {
            issuerId: 'default',
            tokenExpiry: 3600,
            requestMappings: [
              {
                requestParam: 'grant_type',
                match: 'client_credentials',
                claims: {
                  iss: issuer,
                  aud: [audience],
                  sub: '${oid}',
                  oid: '${oid}',
                  name: '${name}',
                  scp: 'access_as_user',
                },
              },
            ],
          },
        ],
      }),
    })
    .withWaitStrategy(
      Wait.forHttp('/default/.well-known/openid-configuration', 8080),
    )
    .start()
}

function startAzurite(network: StartedNetwork) {
  return new GenericContainer('mcr.microsoft.com/azure-storage/azurite:3.35.0')
    .withCommand([
      'azurite-blob',
      '--blobHost',
      '0.0.0.0',
      '--skipApiVersionCheck',
    ])
    .withNetwork(network)
    .withNetworkAliases('azurite')
    .withExposedPorts({ container: 10000, host: blobPort })
    .start()
}

async function createMediaContainer(azurite: StartedTestContainer) {
  const endpoint = `http://${azurite.getHost()}:${azurite.getMappedPort(10000)}`
  const storage = BlobServiceClient.fromConnectionString(
    storageConnection(endpoint),
  )
  await storage.setProperties({
    cors: [
      {
        allowedOrigins: '*',
        allowedMethods: 'GET',
        allowedHeaders: '*',
        exposedHeaders: 'Content-Length',
        maxAgeInSeconds: 3600,
      },
    ],
  })
  await storage.getContainerClient('media').create()
}

async function startServiceBus(network: StartedNetwork) {
  const config = await readFile(
    path.join(
      root,
      'tests/PromptCards.IntegrationTests/Messaging/servicebus-config.json',
    ),
    'utf8',
  )
  return new GenericContainer(
    'mcr.microsoft.com/azure-messaging/servicebus-emulator:2.0.1',
  )
    .withNetwork(network)
    .withNetworkAliases('servicebus')
    .withExposedPorts(5300)
    .withCopyContentToContainer([
      {
        content: config,
        target: '/ServiceBus_Emulator/ConfigFiles/Config.json',
        mode: 0o644,
      },
    ])
    .withEnvironment({
      ACCEPT_EULA: 'Y',
      SQL_SERVER: 'sql',
      MSSQL_SA_PASSWORD: sqlPassword,
      SQL_WAIT_INTERVAL: '0',
    })
    .withWaitStrategy(Wait.forHttp('/health', 5300))
    .withStartupTimeout(120_000)
    .start()
}

async function migrate(image: GenericContainer, network: StartedNetwork) {
  let output = ''
  try {
    await image
      .withNetwork(network)
      .withCommand(['migrate'])
      .withEnvironment({ ConnectionStrings__PromptCards: database })
      .withLogConsumer((log) => log.on('data', (line) => (output += line)))
      .withWaitStrategy(Wait.forOneShotStartup())
      .withStartupTimeout(120_000)
      .start()
  } catch (error) {
    throw new Error(`The migrations failed.\n${output}`, { cause: error })
  }
}

function startApi(image: GenericContainer, network: StartedNetwork) {
  const results = path.join(import.meta.dirname, '../test-results')
  mkdirSync(results, { recursive: true })

  return image
    .withNetwork(network)
    .withExposedPorts({ container: 8080, host: apiPort })
    .withEnvironment({
      Authentication__Authority: issuer,
      Authentication__Audience: audience,
      Authentication__RequireHttpsMetadata: 'false',
      Cors__AllowedOrigins__0: webOrigin,
      ConnectionStrings__PromptCards: database,
      ServiceBus__ConnectionString:
        'Endpoint=sb://servicebus;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;',
      ServiceBus__QueueName: 'api',
      Media__ConnectionString: storageConnection('http://azurite:10000'),
    })
    .withLogConsumer((log) =>
      log.pipe(createWriteStream(path.join(results, 'api.log'))),
    )
    .withWaitStrategy(Wait.forHttp('/health', 8080))
    .start()
}

function storageConnection(endpoint: string) {
  return `DefaultEndpointsProtocol=http;AccountName=${storageAccount};AccountKey=${storageKey};BlobEndpoint=${endpoint}/${storageAccount}`
}
