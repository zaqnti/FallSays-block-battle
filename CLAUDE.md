# CLAUDE.md —— 索引（规则以 AGENTS.md 为准）

本文件只保留三条最容易违反的流程规则，其余全部在 `AGENTS.md`：

1. **动手前先对齐最新状态**：`git log --oneline -15` + `git status --short`，再读要改文件的当前内容；以磁盘最新为准，冲突时用更新后的那份（详见 `AGENTS.md` §1）。
2. **每轮结束提交一次**：代码/文档在本仓库 `git add` → `git commit`，说明格式 `动词 + 对象：做了什么（为什么）`；本地记忆写在 `.dsh/memory/`（不随公开仓库分发），提交到该目录自己的 git 仓库，说明以「记忆：」开头；只读/审计轮也要写 `SESSION_LOG.md`。外层 `git status --short` 为空才算收尾；“上传 git” = 本地提交；远程 push / 建库 / 改远程地址必须先经用户逐次同意（详见 `AGENTS.md` §2）。
3. **改完必须验证**：`dotnet build godot\BallGame.csproj` 0 错误 + `runtime\python.exe tools\验收.py` 四步全过，只算通过 L0–L2 技术门槛；玩家可见改动还须按 `开发流程设计.md` 走 G2 玩家流程，未走完只能写“待验收”（详见 `AGENTS.md` §4）。

完整规范：`AGENTS.md`（总纲 + 代码铁律 + 文档地图）；机制细节：`机制约定/`；玩家说明：`help.md`；日志格式：`日志规范.md`；历史改动：`往期更新日志/`。
