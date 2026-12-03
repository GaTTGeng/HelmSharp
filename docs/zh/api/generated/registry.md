# HelmSharp.Registry API

> 生成内容。本页由 `docs/scripts/generate-api-reference.ps1` 根据公开 C# 声明生成。人工整理的使用建议在对应包页面中维护。

此页列出公开类型和成员，便于查找。使用建议、边界和示例请先阅读对应包文档。


## InMemoryRegistryCredentialStore

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/InMemoryRegistryCredentialStore.cs` |

### 方法
- `GetAsync(...)`
- `RemoveAsync(...)`
- `SetAsync(...)`

## IOciRegistryClient

| 字段 | 值 |
| --- | --- |
| 类型类别 | `interface` |
| 源文件 | `src/HelmSharp.Registry/IOciRegistryClient.cs` |

## IRegistryCredentialProvider

| 字段 | 值 |
| --- | --- |
| 类型类别 | `interface` |
| 源文件 | `src/HelmSharp.Registry/IRegistryCredentialProvider.cs` |

## IRegistryCredentialStore

| 字段 | 值 |
| --- | --- |
| 类型类别 | `interface` |
| 源文件 | `src/HelmSharp.Registry/IRegistryCredentialStore.cs` |

## OciChartPushResult

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciChartPushResult.cs` |

### 属性
- `ChartName`
- `ChartVersion`
- `Digest`
- `HasProvenance`
- `Reference`
- `ResolvedReference`

## OciRegistryClient

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryClient.cs` |

### 方法
- `Dispose(...)`
- `ListTagsAsync(...)`
- `LoginAsync(...)`
- `LogoutAsync(...)`
- `PullAsync(...)`
- `PushAsync(...)`
- `PushChartAsync(...)`

## OciRegistryErrorKind

| 字段 | 值 |
| --- | --- |
| 类型类别 | `enum` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryErrorKind.cs` |

## OciRegistryException

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryException.cs` |

### 属性
- `Kind`
- `RegistryErrorCode`
- `RetryAfter`
- `StatusCode`

## OciRegistryRequest

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryRequest.cs` |

### 属性
- `AcceptMediaTypes`
- `AdditionalHeaders`
- `ContentFactory`
- `ExplicitCredential`
- `MaxResponseBytes`
- `Method`
- `PathAndQuery`
- `Registry`

## OciRegistryResponse

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryResponse.cs` |

### 属性
- `ContentLength`
- `ContentType`
- `Digest`
- `Link`
- `Location`
- `StatusCode`

### 方法
- `Dispose(...)`
- `ReadContentAsBytesAsync(...)`

## OciRegistryTransport

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryTransport.cs` |

### 方法
- `Dispose(...)`
- `SendAsync(...)`

## OciRegistryTransportOptions

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/OciRegistryTransportOptions.cs` |

### 属性
- `AllowPlainHttp`
- `CaFilePath`
- `ClientCertificate`
- `ClientCertificateFilePath`
- `ClientKeyFilePath`
- `CustomTrustedRoots`
- `HelmRegistryConfigPath`
- `InsecureSkipTlsVerify`
- `MaxErrorBodyBytes`
- `MaxMetadataResponseBytes`
- `MaxRedirects`
- `MaxResponseBytes`
- `Proxy`
- `RequestTimeout`
- `UseProxy`
- `UserAgent`

## RegistryCredential

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/RegistryCredential.cs` |

### 属性
- `Password`
- `Username`

## RegistryCredentialResolver

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/RegistryCredentialResolver.cs` |

### 方法
- `ResolveAsync(...)`

## RegistryCredentialStoreException

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/RegistryCredentialStoreException.cs` |

## SecureRegistryCredentialStore

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/SecureRegistryCredentialStore.cs` |

### 方法
- `GetAsync(...)`
- `RemoveAsync(...)`
- `SetAsync(...)`

## SecureRegistryCredentialStoreOptions

| 字段 | 值 |
| --- | --- |
| 类型类别 | `class` |
| 源文件 | `src/HelmSharp.Registry/SecureRegistryCredentialStoreOptions.cs` |

### 属性
- `AllowInsecurePlaintextFallback`
- `ServiceName`
- `StorageDirectory`
