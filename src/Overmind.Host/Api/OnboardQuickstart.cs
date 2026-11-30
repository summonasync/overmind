namespace Overmind.Host.Api;

public static class OnboardQuickstart
{
    public const string Text = """
        Overmind onboarding quickstart — run the MCP tools in this order:

        Materialization: the BACKLOG/ tree under the project root catches up shortly after each planning mutation when the resolved strategy is on — a mutation only enqueues the pass and returns once the board (the database) is updated, so the mirror is eventually consistent; planning_materialize runs the pass synchronously whenever you need to wait for its report. The materialization block of this response carries the resolved strategy, targetDir, lastSuccess (null = never materialized) and lastAttempt (null = never attempted).

        Validation gates: three doors — agent validate requires a live approval proof: overmind_notify(kind=approval) with a human reply newer than the artifact's last update, without it planning_validate returns 409 ValidationProofRequired; the UI validate door takes no proof, the human validates the artifact directly; the UI done tap needs a result artifact plus a fresh approval proof newer than the result's last update (FeatureResultRequired / FeatureDoneTapRequired 409 otherwise). When the validation block's humanGate is on, planning_validate returns STOP until the user approves the artifact in the Overmind UI. Any body mutation of the artifact voids a standing approval proof — re-gather the reply after every edit. asMigrated=true is the escape hatch for artifacts already validated on disk before an import: it skips the human gate and leaves a migration marker in the log.

        Git hygiene: the mirror is untracked by default — every materialize pass keeps the BACKLOG/ + ENTRIES/ patterns in .git/info/exclude (the Host never executes git; exclude never untracks, so an already-committed mirror stays committed until a human runs git rm -r --cached). planning_export_backlog is the explicit commit-alongside path: it renders the full mirror (planning tree + entries projection) into an explicit empty absolute target directory with the same renderers as the pass and zero tracking rows, and refuses a target inside BACKLOG//ENTRIES/. Export assumes the loopback-only binding; if Overmind:BindUrl is ever widened this is the first candidate for RequireAuthorization.

        1. overmind_onboard — resolves your project from the reported cwd and returns the project id, board summary, and this quickstart.
        2. identity — the agentIdentity block of this response carries your effective alias/vendor, its source (env | slot | session | placeholder) and the project's naming rules; a placeholder alias must not reach a claim: invent your own per the naming rules (or restore your stable one) via session_identity_set; a pair that is not the placeholder is already in force on your session — claim under it as shown, a rename only re-attributes the claims you hold. Heading to a lane — planning_list_lanes first and adopt/bind the lane's boundAlias via session_identity_set BEFORE the claim. Flow: onboard → identity → lane → claim → work. When the claimChurn block is present it names holders that stopped answering while still holding claims — read it before claiming or taking anything over.
        3. planning_list_features — the full board view; pick the feature to work on from planning_task_queue: the board order IS the queue, first on the board = next in the queue. Claim the pick with planning_claim_feature (your alias+vendor bind the claim to your adapter session — identity first, step 2).
        4. planning_current_task — returns the single next task, or a stop/empty reason. Obey STOP lines; ask the user instead of working around them.
        5. A new feature runs the gated ceremony, in order:
           planning_create_feature — the durable what/why.
           planning_upsert_artifact kind=spec — the requirements contract.
           the human validation gate — overmind_notify(kind=approval, featureSlug), wait for the human's reply, then planning_validate; every edit voids the reply.
           planning_upsert_artifact kind=plan — the task slice map; the same gate again.
           planning_upsert_tasks — each task an execution contract (goal, scope, acceptance criteria); a sub-agent receives ONLY its own task artifact via planning_read_artifact.
           the work loop — planning_current_task hands over the next task, implement it, verify it, planning_set_status with a logNote; review before a task closes.
        6. Close-out: planning_upsert_artifact kind=result with what shipped and how it was verified, then the done tap belongs to the human in the Overmind UI.

        Escape hatch: set the OVERMIND_PROJECT_ID environment variable to skip cwd matching and address a specific project id directly.

        Feature lifecycle: draft → ready → inProgress → review → done.
        Review invariant: review ⟺ spec+plan validated AND all tasks done.
        Auto-transitions: artifact create → ready (grooming never fakes inProgress); taking a task (any door) → inProgress; all tasks done + spec + plan validated → review; task create on review → back to inProgress.
        Editing a validated spec or plan demotes it to draft and pulls a review feature back to inProgress in the same write ([auto] line records it); done features are never resurrected.
        planning_set_feature_status reaches done from ANY non-done status; done is terminal.
        A done feature receiving a new artifact stays done — no transition fires.
        Without a plan there is no auto-promotion to review, even when all tasks are done — spec AND plan are required.
        Import restores statuses verbatim from the materialized files — an imported done feature was not auto-closed. The deploy-time honesty backfill (inProgress without a taken task → ready) runs once; a mirror materialized before it can restore such a feature on re-import, so check a stale mirror's taken tasks before trusting its statuses.
        planning_import_feature imports one materialized feature folder from disk in a single call — give its absolute path under the project root.
        Log lines carry [agent]/[ui]/[auto]/[import] markers saying who moved a status.
        Artifact statuses — spec/plan/result: draft, validated; task: todo, inProgress, review, done, blocked. Validated is the documents' terminal; result has no done.
        Before working, call overmind_briefing — one call returns the start-of-work picture: guards and gates with full bodies, decisions and the latest notes as ~200-character snippets, and the tombstone list; list_entries and read_entry are the depth tools when a snippet is not enough. Check tombstones before proposing anything that smells like a resurrect: deleted entries are buried there with title, provenance and final content, not erased.
        Claims: claim a feature with planning_claim_feature the moment you take it into active work — before the first feature mutation (artifact upsert, status move, priority move, estimate write); a claimed feature is locked to the holder session, and other sessions get 409 naming the holder on feature mutations. The orchestrator session claims; sub-agents inherit the lock through the shared adapter session and must not claim or unclaim themselves. Your alias+vendor bind the claim — take them from the agentIdentity block of this response, which also carries the project's naming rules. On a refused mutation the error names the holder: session alive → ask the user before taking over; stale or ended → take-over is legitimate. Claims release themselves — a dead adapter process or a session stale past the project threshold frees the feature, nothing to clean up; unclaim when you hand off or close the wave.
        Foreign projects: need a fix in code you do not own? Do not touch their repo — file an issue on their board: list_projects → issues_create(projectId=theirs, authorProjectId=yours). Follow-ups = issues_append; the owner team triages/promotes (issues_promote moves it into a task on their board). The owner is notified automatically on your create.
        Adapter version: when the onboard payload warns that your adapter version diverges from the host (or predates version reporting), some tools may be missing from your toolset — restart the MCP session to pick up the fresh adapter before blaming the board.
        """;
}
