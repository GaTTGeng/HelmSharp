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
