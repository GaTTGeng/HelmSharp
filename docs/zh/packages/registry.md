# HelmSharp.Registry

`HelmSharp.Registry` 提供 OCI registry 工作的扩展契约。大多数应用无需直接安装；高层包已经引用它。

```powershell
dotnet add package HelmSharp.Registry --version 2.1.0
```

`OciRegistryClient` 实现了 `IOciRegistryClient`，提供凭据登录/登出、经过校验的 OCI Chart 拉取（`PullAsync`）、OCI Chart 推送（`PushAsync` / `PushChartAsync`）以及作用域限定的 OCI 标签列举（`ListTagsAsync`）。在实现集成前，查看[兼容性边界](../helm-compatibility.md)和[生成的 Registry API](../api/generated/registry.md)。

OCI Chart 拉取会在发送任何注册表请求前校验引用：接受 `oci://host[:port]/repository/chart`，后面可选 OCI 标签或小写 `sha256`/`sha512` 摘要（标签与摘要不能同时存在）。仓库路径必须为小写，标签须符合 OCI 字符规则。单独传入的版本会将 SemVer 构建元数据中的 `+` 转换为 `_`；若引用中已有标签，版本必须与标签原文一致；摘要引用不能同时指定版本。

## OCI Chart 拉取

`OciRegistryClient.PullAsync`、`HelmChartRepository.PullChartAsync` 与 `HelmClient.PullAsync` / `TemplateAsync` / `UpgradeInstallAsync` 共用经过校验的 OCI 拉取流水线：

- **支持的制品**：OCI Image Manifest v1（`schemaVersion: 2`、`mediaType: application/vnd.oci.image.manifest.v1+json`），包含 Helm Chart 配置（`application/vnd.cncf.helm.config.v1+json`，具有非空 `name` 和 `version`）、恰好一个 Chart 内容层（`application/vnd.cncf.helm.chart.content.v1.tar+gzip`）以及可选的来源证明层（`application/vnd.cncf.helm.chart.provenance.v1.prov`）。标签拉取和摘要拉取（`@sha256:...` / `@sha512:...`）均会在写入磁盘前严格校验精确长度与摘要。
- **原子暂存与归档安全**：由 Chart 配置派生的归档文件名会在下载 Chart 层前校验路径穿越。`OciRegistryClient.PullAsync` 通过临时文件原子写入 `.tgz`（存在时同步写入 `.tgz.prov`），失败或取消时清理所有半成品。`HelmChartRepository` 与 `HelmClient` 还会复用 `HelmChartArchiveLimits`（下载前检查压缩大小，解压时检查总大小、单条目大小、条目数与压缩比）及 `HelmArchivePath` 路径穿越检查，确保恶意归档或解压炸弹不会落盘或逃逸目标目录。
- **不支持的拉取情况**：OCI Image Index / 多制品清单、Docker v2 schema 2 清单、未知或重复层以及缺失或非法的配置元数据均会明确拒绝。

## OCI Chart 推送

`OciRegistryClient.PushAsync`、`OciRegistryClient.PushChartAsync` 与 `HelmClient.PushAsync` 通过 `OciRegistryTransport` 上传 Helm OCI Chart 制品：

- **上传格式与确认要求**：在发起网络 I/O 前校验目标 `oci://` 引用（拒绝摘要目标、非法引用及损坏归档），依次上传 Helm Chart 配置 blob（`application/vnd.cncf.helm.config.v1+json`）、Chart 归档层（`application/vnd.cncf.helm.chart.content.v1.tar+gzip`）及可选同级 `.tgz.prov` 来源证明层（`application/vnd.cncf.helm.chart.provenance.v1.prov`），最后发布 OCI Image Manifest v1（`application/vnd.oci.image.manifest.v1+json`）。仅当注册表明确确认清单发布（`201 Created` 或 `200 OK`）且返回的 `Docker-Content-Digest`（若存在）与上传摘要一致时才视为成功，并通过 `OciChartPushResult` 返回发布标签引用、清单摘要及不可变摘要引用（`oci://host/repo@sha256:...`）。`HelmClient.PushAsync` 会将 Chart 目录打包至临时目录并在结束后清理，绝不会在仅完成本地打包时报告成功。
- **幂等性与标签替换策略**：Blob 上传按 SHA-256 摘要幂等去重（通过 `HEAD /v2/{repo}/blobs/{digest}` 复用已存在的 blob）。清单 `PUT` 遵循 Helm CLI 与 OCI Distribution Spec 语义：允许替换标签的注册表会就地更新可变标签；遇到不可变标签冲突（`409 Conflict` → `OciRegistryErrorKind.Conflict`）、不支持的媒体类型（`415 Unsupported Media Type` → `OciRegistryErrorKind.UnsupportedMediaType`）、限流（`429`）、认证失败（`401`/`403`）、部分上传失败、跨主机上传 `Location` 或取消操作时均明确失败并输出脱敏诊断信息。

## OCI 标签列举

`OciRegistryClient.ListTagsAsync` 通过 `OciRegistryTransport` 列举规范化 `oci://host[:port]/repository` 引用（不含标签与摘要）的已发布标签：

- **作用域分页与确定性输出**：请求 `GET /v2/{repository}/tags/list`，校验每页 JSON 响应中的 `"name"` 与请求仓库完全匹配且包含合法 OCI 标签名（兼容空数组 `[]` 与 `null`），按 RFC 8288 跟随同源、同协议且同仓库路径的 `Link`（`rel="next"`）分页链接，并返回去重、按字典序确定性排列的完整标签列表。
- **安全边界与错误处理**：在发起网络 I/O 前拒绝非法引用，拒绝格式错误或跨源/跨仓库的 `Link` 头，检测重复页 URL 与重复 `last` 游标，限制最大页数、最大标签总数及单页响应大小，并安全传播 `OciRegistryException`（`401`/`403`/`404`/`429` 含 `RetryAfter`）与调用方 `CancellationToken` 取消。

## Helm CLI 互操作与交付边界

跨工具互操作在 CI 中针对本地 OCI Distribution Spec v1.1 注册表与 Helm CLI `v4.2.2` 进行自动化验证（`OciPushPullInteropTests`）：

- **已验证流程**：HelmSharp 推送 → `helm pull`（含 `--prov`）、`helm push` → HelmSharp 拉取（按标签及不可变 `@sha256:` 摘要）、带 Bearer 认证与 SemVer 构建元数据标签规范化（`+` → `_`）的跨工具推拉，以及 HelmSharp 推送/拉取/标签列举闭环（含可变标签就地覆盖与不可变标签 `409 Conflict` 处理）。跨工具归档字节、`.tgz.prov` 字节、Chart 元数据及注册表清单 SHA-256 摘要完全一致。
- **明确限制**：支持的制品限于单制品 OCI Image Manifest v1 Chart（`application/vnd.oci.image.manifest.v1+json`、`application/vnd.cncf.helm.config.v1+json`、`application/vnd.cncf.helm.chart.content.v1.tar+gzip` 以及可选 `application/vnd.cncf.helm.chart.provenance.v1.prov`）。OCI Image Index / 多制品清单、Docker v2 schema 2 清单、Docker `credHelpers`/`credsStore`、`Digest`/`Negotiate`/`NTLM` 认证质询以及云厂商原生 SDK 令牌交换均不在支持边界内。完整矩阵见 [OCI 兼容性契约](../helm-compatibility.md#oci-注册表推送、拉取、标签列举与互操作契约)。

## 注册表凭据解析

调用 `RegistryCredentialResolver.ResolveAsync` 时传入主机名或带方括号的 IPv6 地址，可附加端口。解析器将 DNS 名称转换为小写 ASCII IDN，并规范化 IP 地址。显式端口属于凭据范围，包括 443。注册表参数不能包含协议、仓库路径、用户信息、查询字符串或片段。

凭据来源按以下优先级解析。

1. 本次操作显式提供的 `RegistryCredential`。
2. 当 `HELMSHARP_REGISTRY_HOST` 与注册表匹配时，读取 `HELMSHARP_REGISTRY_USERNAME` 和 `HELMSHARP_REGISTRY_PASSWORD`。两者均为必填。未绑定主机的环境凭据会被忽略。
3. 显式指定的 Helm 配置文件，或由 `HELM_REGISTRY_CONFIG` 指定的文件。支持读取 `auths` 下的 `auth` 字段，其值为 UTF-8 `username:password` 的 Base64 编码。键可以是主机及可选端口，也可以是根路径的 HTTPS URL。同一规范化注册表的重复条目会报错。
4. 可选的 `IRegistryCredentialProvider`。它接收规范化的主机及端口，返回对应凭据或 null。

文件或条目缺失时会继续检查下一来源。适用于当前主机的 `credHelpers` 条目或已配置的 `credsStore` 会明确报错。配置不支持令牌字段，也不支持用独立用户名和密码字段代替 `auth`。解析器只读取凭据，诊断信息不包含输入值和文件路径。自定义提供程序应对诊断信息中的秘密值脱敏。

TLS 验证、自定义 CA、客户端证书和代理属于传输层。登出应从可写存储中移除精确匹配的主机及端口。显式凭据、环境凭据和只读 Helm 配置仍可用。

## 安全凭据存储

`IRegistryCredentialStore` 扩展了 `IRegistryCredentialProvider`，为规范化后的注册表主机及端口提供 `SetAsync` 和 `RemoveAsync`。

- `SecureRegistryCredentialStore` 使用 Windows DPAPI（按用户加密的二进制文件）、macOS 钥匙串（通过标准输入调用 `/usr/bin/security`）或 Linux Secret Service（通过标准输入和 D-Bus 调用 `secret-tool`）保存凭据。默认持久化路径不会将可复用的明文密码或可逆 Base64 `auth` 写入磁盘。
- 当主机缺少可用的安全操作系统凭据存储时（例如无 D-Bus Secret Service 的无头 Linux 容器或 CI 环境），`SecureRegistryCredentialStore` 默认快速失败并抛出 `RegistryCredentialStoreException`，且诊断信息不包含秘密值、输入值和存储路径。
- 如果调用方明确接受在不支持安全存储的主机上使用未加密文件回退，必须显式设置 `SecureRegistryCredentialStoreOptions.AllowInsecurePlaintextFallback = true`。回退仅在安全存储不可用时触发，不会因安全存储本身报错而静默降级；回退文件采用原子写入和受限 Unix 权限（`0600`）。
- `InMemoryRegistryCredentialStore` 提供线程安全、不落盘的内存实现，适用于测试、CI、容器或自定义宿主。

`HelmClient.RegistryLoginAsync` 和 `HelmClient.RegistryLogoutAsync` 使用 `HelmExecutionOptions.RegistryCredentialStore`（默认为 `SecureRegistryCredentialStore`），并原子更新 `HelmExecutionOptions.RegistryConfigPath`（默认 `~/.helmsharp/registry/config.json`，Unix 上权限为 `0600`）中的无秘密元数据，同时保留其他注册表和无关顶层字段。遇到格式错误的配置文件时默认快速失败，不修改已存储的凭据。

## OCI 注册表 HTTP 传输层

`OciRegistryTransport` 基于 `RegistryCredentialResolver` 和可注入的 `HttpMessageHandler`（或内部配置的 `SocketsHttpHandler`）提供可取消的 OCI Distribution Spec HTTP 传输层。

### 支持的认证与提供程序边界

- **初始请求**：初始请求不会预先发送 `Authorization` 请求头，仅在目标注册表源返回 HTTP `401 Unauthorized` 后解析凭据。
- **Bearer 令牌交换（`WWW-Authenticate: Bearer`）**：当 `realm` 为不含用户信息的有效 HTTPS URI 时受支持（仅当启用 `OciRegistryTransportOptions.AllowPlainHttp` 且注册表请求本身使用 HTTP 时才允许明文 HTTP `realm`）。若 `RegistryCredentialResolver` 为规范化后的注册表主机及端口返回了凭据，则通过 HTTP `Basic` 向令牌端点请求令牌；若未配置凭据，则发起匿名令牌请求（兼容 GHCR、Docker Hub 等公共注册表）。同时兼容 JSON 响应中的 `token` 和 `access_token` 字段。
- **HTTP Basic（`WWW-Authenticate: Basic`）**：当为规范化后的注册表主机及端口解析到凭据时受支持。
- **不支持或被拒绝的质询**：`Digest`、`Negotiate`、`NTLM`、格式错误的 `WWW-Authenticate` 头、缺失或降级的令牌 `realm` 以及无效的令牌响应都会明确抛出 `OciRegistryException`（`OciRegistryErrorKind.AuthenticationChallengeFailed`）。云厂商原生 SDK 令牌交换（如 AWS STS/ECR、GCP IAM、Azure Managed Identity）与外部 Docker credential helpers 不在传输层职责范围内，应通过 `IRegistryCredentialProvider` 或 `RegistryCredential` 接入。

### 重定向隔离、TLS、代理、大小限制与诊断脱敏

- **跨主机重定向凭据隔离**：内部创建的处理器默认禁用自动重定向，注入的 `SocketsHttpHandler` 或 `HttpClientHandler`（含通过 `DelegatingHandler` 包装的实例）也必须设置 `AllowAutoRedirect = false`。传输层按 `MaxRedirects` 上限手动跟踪重定向，拒绝 `https://` 到 `http://` 的降级，并在目标协议、规范化 IDN 主机或端口与已批准源不一致时剥离 `Authorization` 与自定义注册表请求头。跨主机重定向目标返回 `401` 时绝不会触发注册表认证。
- **TLS、自定义 CA、mTLS 与代理**：默认强制使用 HTTPS（`AllowPlainHttp = false`）。`OciRegistryTransportOptions` 支持自定义受信任根 CA（`CaFilePath`、`CustomTrustedRoots`）、双向 TLS 客户端证书（`ClientCertificate`、`ClientCertificateFilePath`/`ClientKeyFilePath`）、显式 `InsecureSkipTlsVerify`（不可与自定义 CA 同时启用）以及显式或系统代理策略（`UseProxy`、`Proxy`）。
- **取消、超时与响应上限**：所有调用均响应调用方 `CancellationToken` 与 `RequestTimeout`。无论是已知 `Content-Length` 还是流式/分块响应，都受 `MaxResponseBytes`（令牌交换受 `MaxMetadataResponseBytes`）限制，超限时抛出 `OciRegistryErrorKind.ResponseLimitExceeded`。
- **脱敏错误翻译**：非成功响应会被翻译为 `OciRegistryException`，包含结构化 `OciRegistryErrorKind`、`StatusCode`、经过校验的 OCI 错误码（`RegistryErrorCode`）以及针对限流（`429`）或不可用（`503`）响应解析出的 `RetryAfter`。密码、Bearer 令牌、`Authorization` 请求头及不受信任的服务端错误正文绝不会进入异常诊断信息。
