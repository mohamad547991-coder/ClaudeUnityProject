mkdir -p .work/visual-upgrade/receipts
orca orchestration worker-start --environment local --spec-file .work/visual-upgrade/02-environment-review.md --worktree 'id:d5f93af7-26fc-4acb-ae1a-1c38dcd42191::C:\Users\user\Desktop\ClaudeUnityProject::workspace:b1522796-915e-4f3e-9fff-0e6b57e1c72e' --agent opencode --task-title '02 Environment visual assessment' >.work/visual-upgrade/receipts/02-terminal.out 2>.work/visual-upgrade/receipts/02-terminal.err & p2=$!
orca orchestration worker-start --environment local --spec-file .work/visual-upgrade/03-lighting-review.md --worktree 'id:d5f93af7-26fc-4acb-ae1a-1c38dcd42191::C:\Users\user\Desktop\ClaudeUnityProject::workspace:b1522796-915e-4f3e-9fff-0e6b57e1c72e' --agent opencode --task-title '03 Lighting and Quest assessment' >.work/visual-upgrade/receipts/03-terminal.out 2>.work/visual-upgrade/receipts/03-terminal.err & p3=$!
orca orchestration worker-start --environment local --spec-file .work/visual-upgrade/04-visual-tests.md --worktree 'id:d5f93af7-26fc-4acb-ae1a-1c38dcd42191::C:\Users\user\Desktop\ClaudeUnityProject::workspace:b1522796-915e-4f3e-9fff-0e6b57e1c72e' --agent opencode --task-title '04 Visual validation harness' >.work/visual-upgrade/receipts/04-terminal.out 2>.work/visual-upgrade/receipts/04-terminal.err & p4=$!
s2=0; wait "$p2" || s2=$?
s3=0; wait "$p3" || s3=$?
s4=0; wait "$p4" || s4=$?
echo "02 exit $s2; 03 exit $s3; 04 exit $s4"
