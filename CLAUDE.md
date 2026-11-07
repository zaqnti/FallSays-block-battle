# CLAUDE.md —— 索引（规则以 AGENTS.md 为准）

本文件只保留三条最容易违反的流程规则，其余全部在 `AGENTS.md`：

1. **动手前先对齐最新状态**：`git log --oneline -15` + `git status --short`，再读要改文件的当前内容；以磁盘最新为准，冲突时用更新后的那份（详见 `AGENTS.md` §1）。
2. **每轮结束提交一次（最后必须提交记忆）**：`git add` → `git commit`，说明格式 `动词 + 对象：做了什么（为什么）`；只读/审计轮也要写 `SESSION_LOG.md` 并在给最终答复前提交记忆，`git status --short` 为空才算收尾；“上传 git” = 本地提交，不 push（详见 §2 与 `AGENTS.local.md` §3）。
3. **改完必须验证**：`runtime\python.exe 主程序.py --selftest`，看到 `SELFTEST OK` 才算完成（详见 §4）。

完整规范：`AGENTS.md`（总纲 + 代码铁律 + 文档地图）；机制细节：`机制约定/`；玩家说明：`help.md`；日志格式：`日志规范.md`；历史改动：`往期更新日志/`。
