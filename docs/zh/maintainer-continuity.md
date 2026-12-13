# 发布与安全职责的连续性

[English](../maintainer-continuity.md) · [项目决策权限](./governance.md) · [后备维护者交接清单](./backup-maintainer.md)

## 当前风险与复查日期

截至 **2026-12-13**，项目只记录了一位主要维护者。**项目记录中以下各项的后备负责人均未指定，风险尚未解除。** 本清单说明公开可核实的情况和接手工作所需的权限，不据此认定谁拥有服务访问权，也不授予权限。

**各项建议于 2027-01-15 复查**。如果涉及该项的下一次发布或权属变更更早，则在此之前复查。主要维护者应记录是否有人愿意接手、职责范围是否明确、能否独立访问所需服务。条件不齐时，保留风险项，并在[连续性跟踪单](https://github.com/GaTTGeng/HelmSharp/issues/242)中记录下次复查日期。

## 主要维护者暂时无法参与时

以托管平台和服务商保存的记录为准，不依赖维护者的工作电脑。接手人须同时具备明确的授权和本人账号的访问权限。临时交接时，由有权委派的负责人在受限记录中写明范围、期限及职责交还情况。无人能核实授权时，**暂停相应操作**。不共用账号，不放宽限制，也不把长期未回应视为授权。

### 仓库管理

本项目由 [GitHub 个人账号](https://github.com/GaTTGeng/HelmSharp)持有，并非组织仓库。协作者不能代行[所有者专属权限](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/permission-levels-for-a-personal-account-repository)。后备负责人须有明确职责，且平台角色允许其处理相应事项。其他人只能在已有权限内继续工作。只有所有者能处理的变更，须等其恢复参与、找回账号，或完成符合条件的[所有权交接](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/maintaining-ownership-continuity-of-your-personal-accounts-repositories)。不能假定已有继任者。

### 分支保护与规则集

[CODEOWNERS](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/CODEOWNERS) 负责分派评审，不能证明实际启用了哪些保护措施。接手规则管理的人必须有权查看 GitHub 的生效设置，并能取得经批准的规则记录。恢复受阻的变更前，先核对两者是否一致。缺少任一条件时，暂缓变更，按上述仓库所有权流程处理。

### NuGet 包与可信发布

包所有权与发布审批是两项不同的职责。需逐个确认每个包 ID 的后备所有者，并由获授权的发布维护者遵循[发布指南](./maintainer-release.md)执行发布。现有所有者可在 NuGet.org 核实或移交包所有权。若无人可处理，合法所有者可向 [NuGet 申请权属协助](https://learn.microsoft.com/en-us/nuget/nuget-org/publish-a-package)。

恢复发布前，对照仓库和[发布工作流](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/workflows/release-nuget.yml)核对所有者的[可信发布策略](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)。结合已批准的提交和托管平台的运行记录，核对已发布的包版本。权属、策略或发布审批不明确时，只做不对外发布的构建。

### 私密安全公告

按 [SECURITY.md](https://github.com/GaTTGeng/HelmSharp/blob/master/SECURITY.md) 私下报告安全问题。后备负责人须获授权处理安全事项，并具有相应的[安全公告权限](https://docs.github.com/en/code-security/reference/permissions/repository-security-advisory)。有权管理该公告的人可在私密记录中委派工作。接手人先核对其中尚待决定的事项。没有获授权的响应人员时，保持报告私密并推进账号恢复，不把细节转入公开 Issue。

### 文档与域名

[README](https://github.com/GaTTGeng/HelmSharp/blob/master/README.zh-CN.md) 列出的文档站点位于 GitHub Pages。后备负责人须有权管理 Pages 和[文档工作流](https://github.com/GaTTGeng/HelmSharp/blob/master/.github/workflows/deploy-docs.yml)。根据托管平台上最近一次成功的部署记录及对应提交核对目标地址、重建站点。PR 构建不会部署站点。发布受阻时，读者仍可查看[文档源文件](https://github.com/GaTTGeng/HelmSharp/tree/master/docs)。

目前没有单独记录自定义域名。若日后启用，先记录域名管理职责，并为注册商和 DNS 管理安排可独立操作的后备人员。失去控制权时，由获授权的所有者通过服务商恢复控制并验证域名，再更改目标地址。

### 账号恢复渠道

每位账号持有人都需要一种不依赖日常设备、由服务商支持的恢复方式。负责角色和服务商支持渠道应另存于设备之外、限制访问的记录中。由账号持有人按服务商流程恢复账号，其他人仅凭自己的已有权限继续工作。[GitHub 账号恢复](https://docs.github.com/en/site-policy/other-site-policies/github-account-recovery-policy)不保证成功。恢复失败时，若有其他已独立获授权的所有者则由其接手，否则继续暂停相应操作。不要把个人联系方式、账号凭据或私密工单记录提交到仓库。
