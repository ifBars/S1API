import importlib.util
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[3]
spec = importlib.util.spec_from_file_location('game_update_watch',
                                              ROOT / '.github/scripts/game_update_watch.py')
watch = importlib.util.module_from_spec(spec)
spec.loader.exec_module(watch)

CONFIG = json.loads((ROOT / '.github/game-update-watch.json').read_text(encoding='utf-8'))
watch.configure(CONFIG)
ARCHIVE = CONFIG['repository']
BOT = {'login': 'github-actions[bot]'}
DIALOGUE_PATH = 'ScheduleOne-stripped/Dialogue/DialogueHandler.cs'

DIALOGUE_BEFORE = '''using UnityEngine;

namespace ScheduleOne.Dialogue;
public class DialogueHandler : MonoBehaviour
{
    [Header("References")]
    public DialogueDatabase Database;
    private List<string> _runtimeModules;
    public bool IsPlaying {[CompilerGenerated]
        get; [CompilerGenerated]
        private set; }
    private void Awake();
    public void PlayReaction(string key, float duration, bool network);
    public void ShowWorldspaceDialogue(string text, float duration);
    public void ShowWorldspaceDialogue(string text, float duration, bool force);
    public enum EState
    {
        Idle,
        Talking = 2
    }
}
'''

DIALOGUE_AFTER = (DIALOGUE_BEFORE
                  .replace('    public DialogueDatabase Database;\n', '')
                  .replace('    public void PlayReaction(string key, float duration, bool network);\n',
                           '    public void PlayReaction(string key, float duration);\n')
                  .replace('    private List<string> _runtimeModules;\n',
                           '    private DialogueCollection _collection;\n')
                  .replace('        Talking = 2\n', '        Talking = 2,\n        Waiting\n'))

PATCHES = '''#if (IL2CPPMELON)
using S1Dialogue = Il2CppScheduleOne.Dialogue;
#else
using S1Dialogue = ScheduleOne.Dialogue;
#endif
using HarmonyLib;

namespace S1API.Internal.Patches
{
    [HarmonyPatch(typeof(S1Dialogue.DialogueHandler), nameof(S1Dialogue.DialogueHandler.PlayReaction))]
    internal static class ReactionPatch
    {
        private static void Prefix(S1Dialogue.DialogueHandler __instance, object ___Database) { }
    }

    [HarmonyPatch(typeof(S1Dialogue.DialogueHandler))]
    internal static class AwakePatch
    {
        [HarmonyPatch("Awake")]
        private static void Postfix() { }
    }
}
'''

WRAPPER = '''#if (IL2CPPMELON)
using S1DialogueHandler = Il2CppScheduleOne.Dialogue.DialogueHandler;
#else
using S1DialogueHandler = ScheduleOne.Dialogue.DialogueHandler;
#endif
using S1API.Internal.Utils;

namespace S1API.Entities
{
    public sealed class NPCDialogue
    {
        // DialogueHandler.Awake is mentioned in a comment only and must not count.
        private const string Playing = "IsPlaying";
        internal S1DialogueHandler Handler;
        internal object Modules() => ReflectionUtils.TryGetFieldOrProperty(Handler,
            "_runtimeModules");
        internal void Show() => Handler.ShowWorldspaceDialogue("hi", 1f);
    }
}
'''


def context(revision='a' * 40, parent='b' * 40):
    return watch.Context(ARCHIVE, 'alternate-beta', revision, parent, 'owner/S1API', 'c' * 40, 'beta')


def type_change(name='ScheduleOne.Dialogue.DialogueHandler', namespace='ScheduleOne.Dialogue',
                members=(), status='modified'):
    return watch.TypeChange(name, namespace, DIALOGUE_PATH, status, 'h', 'h', list(members))


def index(files=None):
    files = files if files is not None else {'S1API/Internal/Patches/DialoguePatches.cs': PATCHES,
                                             'S1API/Entities/NPCDialogue.cs': WRAPPER}
    return watch.ModIndex(files, by_name_calls=CONFIG['by_name_reflection_calls'])


def analysis(changes=(('M', DIALOGUE_PATH),), before=DIALOGUE_BEFORE, after=DIALOGUE_AFTER, mods=None):
    sides = {'old': before, 'new': after}
    return watch.analyze(CONFIG, mods or index(), list(changes),
                         lambda side, path: sides[side] if path == DIALOGUE_PATH else '')


class DeclarationParsingTests(unittest.TestCase):
    def setUp(self):
        self.types = watch.parse_declarations(DIALOGUE_BEFORE)
        self.handler = self.types['ScheduleOne.Dialogue.DialogueHandler']

    def test_file_scoped_namespace_nested_types_and_normalization(self):
        self.assertEqual({'ScheduleOne.Dialogue.DialogueHandler',
                          'ScheduleOne.Dialogue.DialogueHandler.EState'}, set(self.types))
        self.assertEqual({'public bool IsPlaying { get; private set; }'}, self.handler['members']['IsPlaying'])
        self.assertEqual({'public DialogueDatabase Database'}, self.handler['members']['Database'])
        self.assertEqual(2, len(self.handler['members']['ShowWorldspaceDialogue']))

    def test_member_level_diff(self):
        changes = {c.name: c for c in watch.diff_declarations(
            self.types, watch.parse_declarations(DIALOGUE_AFTER))}
        handler = {m.name: m for m in changes['ScheduleOne.Dialogue.DialogueHandler'].members}
        self.assertEqual('changed', handler['PlayReaction'].change)
        self.assertEqual('removed', handler['Database'].change)
        self.assertEqual('removed', handler['_runtimeModules'].change)
        self.assertEqual('added', handler['_collection'].change)
        self.assertNotIn('ShowWorldspaceDialogue', handler)

    def test_pure_overload_addition_is_classified_separately(self):
        after = DIALOGUE_BEFORE.replace('    private void Awake();\n',
                                        '    private void Awake();\n    private void Awake(bool late);\n')
        member = watch.diff_declarations(self.types, watch.parse_declarations(after))[0].members[0]
        self.assertEqual(('Awake', 'overload added'), (member.name, member.change))


class ModIndexTests(unittest.TestCase):
    def setUp(self):
        self.index = index()
        self.patches, self.wrapper = self.index.files[1], self.index.files[0]
        self.assertEqual('S1API/Internal/Patches/DialoguePatches.cs', self.patches.path)

    def test_namespace_alias_references_a_type(self):
        self.assertEqual({self.patches, self.wrapper}, set(self.index.referencing(type_change())))
        self.assertEqual({'S1Dialogue.DialogueHandler'},
                         self.patches.namespace_alias_forms('ScheduleOne.Dialogue.DialogueHandler'))
        self.assertEqual([], self.index.referencing(type_change('ScheduleOne.Dialogue.DialogueManager')))

    def test_harmony_targets_through_namespace_alias(self):
        uses = self.patches.uses(type_change())
        self.assertEqual({'PlayReaction', 'Awake'}, {u.member for u in uses if u.kind == 'harmony'})
        self.assertEqual({'Database'}, {u.member for u in uses if u.kind == 'field-injection'})
        self.assertTrue(self.patches.patches(type_change()))
        self.assertFalse(self.wrapper.patches(type_change()))

    def test_namespace_alias_member_access_tolerates_spaces(self):
        source = '''using S1Dialogue = ScheduleOne.Dialogue;
class A { void M() { S1Dialogue . DialogueHandler . IsPlaying.ToString(); } }
class B { void N() { S1Dialogue.DialogueHandler.Database.ToString(); } }
'''
        mod_file = index({'S1API/Entities/Spaced.cs': source}).files[0]
        direct = {u.member for u in mod_file.uses(type_change()) if u.kind == 'direct'}
        self.assertTrue({'IsPlaying', 'Database'} <= direct)

    def test_by_name_reflection_and_member_access(self):
        uses = self.wrapper.uses(type_change())
        self.assertIn(watch.ModUse('by-name', '_runtimeModules', self.wrapper.path), uses)
        # Instance member access is only a heuristic mention, as in the dedicated-server watcher.
        self.assertTrue(self.wrapper.mentions('ShowWorldspaceDialogue'))
        self.assertTrue(self.wrapper.mentions('IsPlaying'))
        self.assertFalse(self.wrapper.mentions('Awake'))

    def test_index_reads_s1api_sources(self):
        mods = watch.ModIndex.from_directory(ROOT, CONFIG['mod_sources'],
                                             by_name_calls=CONFIG['by_name_reflection_calls'])
        paths = [mod_file.path for mod_file in mods.files]
        self.assertIn('S1API/S1API.cs', paths)
        self.assertFalse(any(path.startswith('S1API.Tests/') for path in paths))
        self.assertTrue(any(mod_file.by_name for mod_file in mods.files))


class AssessmentTests(unittest.TestCase):
    def test_removed_and_changed_used_members_are_breaking(self):
        report = analysis().reports[0]
        self.assertEqual('breaking', report.severity)
        findings = {f.change.name: f for f in report.findings}
        self.assertEqual({'harmony', 'direct'}, {u.kind for u in findings['PlayReaction'].uses})
        self.assertEqual({'field-injection'}, {u.kind for u in findings['Database'].uses})
        self.assertEqual({'by-name'}, {u.kind for u in findings['_runtimeModules'].uses})
        self.assertEqual(['Awake', 'PlayReaction'], report.patched_members)

    def test_by_name_reflection_alone_is_breaking(self):
        mods = index({'S1API/Entities/NPCDialogue.cs': WRAPPER})
        change = type_change(members=[watch.MemberChange('_runtimeModules', 'removed', ['x'], [])])
        self.assertEqual('breaking', watch.assess(change, mods).severity)

    def test_overload_addition_breaks_only_name_only_lookups(self):
        overload = watch.MemberChange('Awake', 'overload added', [], ['private void Awake(bool late)'])
        self.assertEqual('breaking', watch.assess(type_change(members=[overload]), index()).severity)
        overload = watch.MemberChange('_runtimeModules', 'overload added', [], ['x'])
        mods = index({'S1API/Entities/NPCDialogue.cs': WRAPPER})
        self.assertEqual('review', watch.assess(type_change(members=[overload]), mods).severity)

    def test_overload_addition_does_not_break_signature_specific_patches(self):
        source = '''using HarmonyLib;
using S1Dialogue = ScheduleOne.Dialogue;
[HarmonyPatch]
internal static class SavePatches
{
    [HarmonyPatch(typeof(S1Dialogue.DialogueHandler), "Awake", new Type[] { typeof(string) })]
    [HarmonyPostfix]
    private static void Postfix() { }
}
'''
        mods = index({'S1API/Internal/Patches/SavePatches.cs': source})
        uses = mods.files[0].uses(type_change())
        self.assertEqual({('harmony-signature', 'Awake')}, {(u.kind, u.member) for u in uses
                                                             if u.kind in watch.HARMONY_KINDS})
        self.assertTrue(mods.files[0].patches(type_change()))
        overload = watch.MemberChange('Awake', 'overload added', [], ['private void Awake(bool late)'])
        report = watch.assess(type_change(members=[overload]), mods)
        self.assertEqual('review', report.severity)
        self.assertEqual(['Awake'], report.patched_members)
        removed = watch.MemberChange('Awake', 'removed', ['private void Awake(string key)'], [])
        self.assertEqual('breaking', watch.assess(type_change(members=[removed]), mods).severity)
        generic = source.replace('typeof(string)', 'typeof(System.Collections.Generic.List<int>)')
        mods = index({'S1API/Internal/Patches/SavePatches.cs': generic})
        self.assertEqual('review', watch.assess(type_change(members=[overload]), mods).severity)

    def test_separate_harmony_annotations_are_combined(self):
        source = '''using HarmonyLib;
using S1Dialogue = ScheduleOne.Dialogue;
[HarmonyPatch(typeof(S1Dialogue.DialogueHandler))]
internal static class SplitPatches
{
    [HarmonyPatch("Awake")]
    [HarmonyPatch(new Type[] { typeof(int) })]
    [HarmonyPostfix]
    private static void Postfix() { }

    [HarmonyPatch("PlayReaction", new Type[] { typeof(string) })]
    private static void Prefix() { }

    [HarmonyPatch("ShowWorldspaceDialogue")]
    private static void Plain() { }
}
'''
        typed = index({'S1API/Internal/Patches/SplitPatches.cs': source}).files[0].typed
        harmony = {(token, member, kind) for token, member, kind in typed
                   if kind in watch.HARMONY_KINDS}
        handler = 'S1Dialogue.DialogueHandler'
        self.assertEqual({(handler, None, 'harmony'),
                          (handler, 'Awake', 'harmony-signature'),
                          (handler, 'PlayReaction', 'harmony-signature'),
                          (handler, 'ShowWorldspaceDialogue', 'harmony')}, harmony)

    def test_additions_only_are_info_and_removed_types_breaking(self):
        change = type_change(members=[watch.MemberChange('Clear', 'added', [], ['public void Clear()'])])
        self.assertEqual('info', watch.assess(change, index({'S1API/Entities/NPCDialogue.cs': WRAPPER})).severity)
        self.assertEqual({'breaking'}, {r.severity for r in analysis(changes=[('D', DIALOGUE_PATH)]).reports})

    def test_focus_areas_and_other_changes(self):
        result = analysis(changes=[('M', DIALOGUE_PATH), ('A', 'ScheduleOne-stripped/Xbox/Xbox.cs')])
        self.assertEqual(['Dialogue and messaging'], [area['name'] for area, _ in result.focus])
        self.assertEqual(['ScheduleOne-stripped/Xbox/Xbox.cs'], result.added)


class SeriesTests(unittest.TestCase):
    def test_build_labels(self):
        self.assertEqual(('0.4.8', '0.4.8f6'), watch.build_label('0.4.8f6 Alternate'))
        self.assertEqual(('0.5.0', '0.5.0'), watch.build_label('0.5.0 Alternate'))
        self.assertEqual((None, None), watch.build_label(None))
        self.assertLess(watch.version_key('0.4.10'), watch.version_key('0.4.11'))
        self.assertGreater(watch.version_key('0.4.10'), watch.version_key('0.4.9'))

    def test_history_groups_fbumps_and_tooling_commits_into_one_series(self):
        log = '\n'.join([
            '\x1f'.join(['r1', '', '2026-10-01', 'Auto-update for version 0.4.7f12 Alternate']),
            '\x1f'.join(['r2', 'r1', '2026-12-05', 'Auto-update for version 0.4.8f3 Alternate']),
            '\x1f'.join(['r3', 'r2', '2026-12-05', 'fix: stub generator @everyone']),
            '\x1f'.join(['r4', 'r3', '2026-12-06', 'Auto-update for version 0.4.8f4 Alternate']),
        ])
        with patch.object(watch, 'run', return_value=log):
            builds = watch.history('alternate-beta', 'unused', 'ref')
        self.assertEqual(['0.4.7', '0.4.8', '0.4.8', '0.4.8'], [b.series for b in builds])
        self.assertEqual(['0.4.7f12', '0.4.8f3', '', '0.4.8f4'], [b.label for b in builds])
        self.assertEqual(watch.EMPTY_TREE, builds[0].parent)
        anchor, first, latest = watch.series_bounds(builds, '0.4.8')
        self.assertEqual(('r1', 'r2', 'r4'), (anchor.revision, first.revision, latest.revision))
        self.assertNotIn('@everyone', json.dumps([b.state() for b in builds]))

    def test_rewritten_baseline_fails(self):
        def git(*args, **kwargs):
            if 'merge-base' in args:
                raise subprocess.CalledProcessError(1, args)
            return ''
        with patch.object(watch, 'run', side_effect=git):
            with self.assertRaises(subprocess.CalledProcessError):
                watch.pending_builds('unused', 'alternate', 'baseline', [])

    def test_replay_includes_the_named_revision(self):
        calls = []
        full = 'abc1234' + '0' * 33

        def git(*args, **kwargs):
            calls.append(args)
            return full if 'rev-parse' in args else ''
        builds = [watch.Build('alternate', full, 'p', 'd', '0.4.8f3', '0.4.8')]
        with patch.object(watch, 'run', side_effect=git):
            watch.pending_builds('unused', 'alternate', 'abc1234', builds)
            watch.pending_builds('unused', 'alternate', 'abc1234', builds, inclusive=True)
        self.assertEqual(['abc1234', 'abc1234^@'], [args[-1] for args in calls if 'rev-list' in args])

    def test_replay_rejects_a_revision_off_the_first_parent_history(self):
        def git(*args, **kwargs):
            return 'f' * 40 if 'rev-parse' in args else ''
        builds = [watch.Build('alternate', 'a' * 40, 'p', 'd', '0.4.8f3', '0.4.8')]
        with patch.object(watch, 'run', side_effect=git), self.assertRaises(SystemExit):
            watch.pending_builds('unused', 'alternate', 'fffffff', builds, inclusive=True)

    def test_newest_build_ignores_branch_order(self):
        beta = [watch.Build('alternate-beta', 'b6', 'b5', '2026-12-06', '0.4.8f6', '0.4.8')]
        live = [watch.Build('alternate', 'l7', 'l6', '2026-12-05', '0.4.8f7', '0.4.8'),
                watch.Build('alternate', 'l8', 'l7', '2026-12-07', '', '0.4.8')]
        histories = {'alternate': live, 'alternate-beta': beta}
        self.assertEqual('l7', watch.newest_build([live[0], beta[0]], histories).revision)
        self.assertEqual('l7', watch.newest_build([beta[0], live[0]], histories).revision)
        # An unlabelled archive commit inherits its branch's build number.
        self.assertEqual('l8', watch.newest_build([beta[0], live[1]], histories).revision)
        same = watch.Build('alternate', 'l6', 'l5', '2026-12-06', '0.4.8f6', '0.4.8')
        histories['alternate'] = [same]
        self.assertEqual('b6', watch.newest_build([same, beta[0]], histories).revision)
        self.assertIsNone(watch.newest_build([beta[0]], {}))

    def test_baseline_overrides_are_validated(self):
        with patch.dict(os.environ, {'WATCH_BRANCH': 'alternate', 'WATCH_FROM': 'abc1234'}):
            self.assertEqual({'alternate': 'abc1234'}, watch._baselines(CONFIG))
        for env in ({'WATCH_BRANCH': '', 'WATCH_FROM': 'abc1234'},
                    {'WATCH_BRANCH': 'alternate', 'WATCH_FROM': 'main; rm'},
                    {'WATCH_BRANCH': 'nope', 'WATCH_FROM': ''}):
            with patch.dict(os.environ, env), self.assertRaises(SystemExit):
                watch._baselines(CONFIG)


class FakeGitHub:
    def __init__(self, comments=(), current=None, fail=()):
        self.calls = []
        self._comments = list(comments)
        self._current = current
        self._fail = set(fail)

    def comments(self, number):
        return self._comments

    def issue(self, number):
        self.calls.append(('issue', number))
        return self._current

    def __getattr__(self, name):
        def record(*args):
            if name in self._fail:
                raise subprocess.CalledProcessError(1, name)
            self.calls.append((name,) + args)
            return {'number': 1}
        return record

    def named(self, name):
        return [call for call in self.calls if call[0] == name]


def build(label, revision, parent, branch='alternate-beta', counts=None, impact=None):
    item = watch.Build(branch, revision, parent, '2026-12-0' + label[-1], label, '0.4.8')
    item.analysis = impact or analysis()
    item.counts = counts or watch._impact_counts(item.analysis)
    item.context = context(revision, parent)
    return item


def update(new, tracked=(), cumulative=None):
    return watch.SeriesUpdate('0.4.8', list(new), list(tracked), cumulative or analysis(),
                              context(), '0.4.7f12', 'feat/game-0.4.8-port',
                              {'number': 441, 'html_url': 'https://github.com/owner/S1API/pull/441',
                               'state': 'open'})


def issue_for(series_update, state='open', number=7):
    body = watch.render_issue(CONFIG, series_update)
    return {'number': number, 'state': state, 'body': body, 'user': BOT,
            'labels': [{'name': 'game update'}, {'name': 'game update: breaking'}]}


class IssueLifecycleTests(unittest.TestCase):
    def setUp(self):
        output = patch('builtins.print')
        output.start()
        self.addCleanup(output.stop)
        self.quiet = lambda *args: None
        self.f3 = build('0.4.8f3', 'a3' * 20, 'a2' * 20)
        self.f4 = build('0.4.8f4', 'a4' * 20, 'a3' * 20, counts=(0, 0, 0),
                        impact=watch.Analysis([], [], [], watch.Counter()))

    def test_first_build_creates_one_issue_with_state_and_labels(self):
        github = FakeGitHub()
        self.assertEqual('created', watch.sync_series(CONFIG, update([self.f3]), None, github, False,
                                                      self.quiet))
        (_, item), = github.named('create_issue')
        self.assertTrue(item['title'].startswith('Game update 0.4.8: 1 likely breaking'))
        self.assertIn('latest 0.4.8f3 on alternate-beta', item['title'])
        self.assertEqual(['game update', 'game update: breaking'], item['labels'])
        body = item['body']
        self.assertTrue(body.startswith(watch.issue_marker(ARCHIVE, '0.4.8')))
        self.assertEqual(['0.4.8f3'], [b.label for b in watch.parse_state(body)])
        self.assertIn('[#441](https://github.com/owner/S1API/pull/441)', body)
        self.assertIn('Create `feat/game-0.4.8-port` from `beta`', body)
        self.assertIn('by-name reflection', body)
        self.assertEqual([], github.named('comment'))

    def test_fbump_updates_the_same_issue_and_comments(self):
        issue = issue_for(update([self.f3]))
        github = FakeGitHub()
        tracked = watch.parse_state(issue['body'])
        result = watch.sync_series(CONFIG, update([self.f4], tracked), issue, github, False, self.quiet)
        self.assertEqual('updated', result)
        self.assertEqual([], github.named('create_issue'))
        (_, number, body), = github.named('comment')
        self.assertEqual(7, number)
        self.assertTrue(body.startswith(watch.build_marker('alternate-beta', 'a4' * 20)))
        self.assertIn('New build: `0.4.8f4`', body)
        (_, number, fields), = github.named('update_issue')
        self.assertNotIn('state', fields)
        self.assertEqual(['0.4.8f3', '0.4.8f4'], [b.label for b in watch.parse_state(fields['body'])])
        self.assertIn('latest 0.4.8f4', fields['title'])
        self.assertEqual([], github.named('add_labels'))

    def test_missing_breaking_label_is_added_without_removing_others(self):
        issue = issue_for(update([self.f3]))
        issue['labels'] = [{'name': 'game update'}, {'name': 'High'}]
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([self.f4], watch.parse_state(issue['body'])), issue, github,
                          False, self.quiet)
        self.assertEqual([('add_labels', 7, ['game update: breaking'])], github.named('add_labels'))
        self.assertNotIn('labels', github.named('update_issue')[0][2])

    def test_labels_are_applied_before_the_builds_are_recorded(self):
        issue = issue_for(update([self.f3]))
        issue['labels'] = [{'name': 'game update'}]
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([self.f4], watch.parse_state(issue['body'])), issue, github,
                          False, self.quiet)
        names = [call[0] for call in github.calls]
        self.assertLess(names.index('add_labels'), names.index('update_issue'))
        github = FakeGitHub(fail={'add_labels'})
        with self.assertRaises(subprocess.CalledProcessError):
            watch.sync_series(CONFIG, update([self.f4], watch.parse_state(issue['body'])), issue,
                              github, False, self.quiet)
        self.assertEqual([], github.named('update_issue'))

    def test_edits_made_during_analysis_are_reread(self):
        issue = issue_for(update([self.f3]))
        item = '- [ ] Publish an `X.Y.Z-beta.N` prerelease from `beta`.'
        current = dict(issue, body=issue['body'].replace(item, item.replace('[ ]', '[x]')))
        github = FakeGitHub(current=current)
        watch.sync_series(CONFIG, update([self.f4], watch.parse_state(issue['body'])), issue, github,
                          False, self.quiet)
        self.assertIn(item.replace('[ ]', '[x]'), github.named('update_issue')[0][2]['body'])

    def test_port_notes_are_never_truncated(self):
        issue = issue_for(update([self.f3]))
        issue['body'] = issue['body'].replace(watch.DEFAULT_NOTES, 'n' * watch.ISSUE_BODY_LIMIT)
        github = FakeGitHub()
        result = watch.sync_series(CONFIG, update([self.f4], watch.parse_state(issue['body'])), issue,
                                   github, False, self.quiet)
        self.assertTrue(result.startswith('skipped'))
        self.assertEqual([], github.named('update_issue'))

    def test_comment_is_not_repeated_after_a_failed_body_update(self):
        issue = issue_for(update([self.f3]))
        posted = {'user': BOT, 'body': watch.build_marker('alternate-beta', 'a4' * 20) + '\nold'}
        forged = {'user': {'login': 'someone'}, 'body': watch.build_marker('alternate-beta', 'a5' * 20)}
        github = FakeGitHub([posted, forged])
        f5 = build('0.4.8f5', 'a5' * 20, 'a4' * 20)
        watch.sync_series(CONFIG, update([self.f4, f5], watch.parse_state(issue['body'])), issue,
                          github, False, self.quiet)
        self.assertEqual(['### New build: `0.4.8f5` on `alternate-beta`'],
                         [call[2].splitlines()[1] for call in github.named('comment')])

    def test_closed_issue_reopens_only_for_breaking_builds(self):
        issue = issue_for(update([self.f3]), state='closed')
        tracked = watch.parse_state(issue['body'])
        github = FakeGitHub()
        self.assertEqual('updated', watch.sync_series(CONFIG, update([self.f4], tracked), issue,
                                                      github, False, self.quiet))
        self.assertNotIn('state', github.named('update_issue')[0][2])
        f5 = build('0.4.8f5', 'a5' * 20, 'a4' * 20)
        github = FakeGitHub()
        self.assertEqual('reopened', watch.sync_series(CONFIG, update([f5], tracked), issue, github,
                                                       False, self.quiet))
        self.assertEqual('open', github.named('update_issue')[0][2]['state'])
        self.assertIn('Reopened', github.named('comment')[0][2])

    def test_first_build_on_default_branch_calls_for_a_release(self):
        issue = issue_for(update([self.f3]))
        live = build('0.4.8f7', 'b7' * 20, 'b6' * 20, branch='alternate')
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([live], watch.parse_state(issue['body'])), issue, github,
                          False, self.quiet)
        self.assertIn('reached the default game branch', github.named('comment')[0][2])

    def test_new_issue_with_a_default_branch_build_calls_for_a_release(self):
        live = build('0.4.8f7', 'b7' * 20, 'b6' * 20, branch='alternate')
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([self.f3, live]), None, github, False, self.quiet)
        self.assertIn('reached the default game branch', github.named('create_issue')[0][1]['body'])
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([self.f3]), None, github, False, self.quiet)
        self.assertNotIn('reached the default game branch', github.named('create_issue')[0][1]['body'])

    def test_tooling_commit_touching_a_referenced_type_is_announced(self):
        issue = issue_for(update([self.f3]))
        tooling = build('0.4.8f3', 'c2' * 20, 'a3' * 20, counts=(0, 0, 1),
                        impact=watch.Analysis([], [], [], watch.Counter()))
        tooling.label = ''
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([tooling], watch.parse_state(issue['body'])), issue, github,
                          False, self.quiet)
        self.assertEqual(1, len(github.named('comment')))

    def test_quiet_tooling_commit_updates_state_without_comment(self):
        issue = issue_for(update([self.f3]))
        tooling = build('0.4.8f3', 'c1' * 20, 'a3' * 20, counts=(0, 0, 0),
                        impact=watch.Analysis([], [], [], watch.Counter()))
        tooling.label = ''
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([tooling], watch.parse_state(issue['body'])), issue, github,
                          False, self.quiet)
        self.assertEqual([], github.named('comment'))
        self.assertEqual(2, len(watch.parse_state(github.named('update_issue')[0][2]['body'])))

    def test_checked_items_and_notes_survive_a_refresh(self):
        first = issue_for(update([self.f3]))
        item = '- [ ] Publish an `X.Y.Z-beta.N` prerelease from `beta`.'
        self.assertIn(item, first['body'])
        first['body'] = (first['body'].replace(item, item.replace('[ ]', '[x]'))
                         .replace(watch.DEFAULT_NOTES, 'Dialogue port done in #450.'))
        github = FakeGitHub()
        watch.sync_series(CONFIG, update([self.f4], watch.parse_state(first['body'])), first, github,
                          False, self.quiet)
        body = github.named('update_issue')[0][2]['body']
        self.assertIn(item.replace('[ ]', '[x]'), body)
        self.assertIn('Dialogue port done in #450.', body)
        self.assertNotIn(watch.DEFAULT_NOTES, body)

    def test_dry_run_writes_nothing(self):
        class Refuse:
            def __getattr__(self, name):
                raise AssertionError(f'dry run called {name}')
        issue = issue_for(update([self.f3]))
        watch.sync_series(CONFIG, update([self.f3]), None, Refuse(), True, self.quiet)
        watch.sync_series(CONFIG, update([self.f4], watch.parse_state(issue['body'])), issue,
                          Refuse(), True, self.quiet)

    def test_only_trusted_issues_are_recognised(self):
        body = watch.issue_marker(ARCHIVE, '0.4.8')
        issues = [{'number': 3, 'body': body, 'user': {'login': 'someone'}},
                  {'number': 9, 'body': body, 'user': BOT},
                  {'number': 12, 'body': body, 'user': BOT}]
        self.assertEqual({'0.4.8': issues[1]}, watch.series_issues(CONFIG, issues))

    def test_large_reports_fit_and_archive_text_cannot_break_out_of_code(self):
        result = analysis()
        result.reports[0].change.members[0].after.append('void X() ``` @everyone')
        result.reports[0].change.members[0].after.extend(f'public void Extra{i}()' for i in range(400))
        series_update = update([self.f3], cumulative=result)
        full = watch.render_issue(CONFIG, series_update, level=None)
        self.assertIn('public void Extra399()', full)
        self.assertNotIn('``` @everyone', full)
        fitted = watch._fit(lambda level: watch.render_issue(CONFIG, series_update, level=level),
                            len(full) - 1)
        self.assertLess(len(fitted), len(full))
        self.assertEqual(1, len(watch.parse_state(fitted)))
        tiny = watch._fit(lambda level: watch.render_issue(CONFIG, series_update, level=level), 3000)
        self.assertLessEqual(len(tiny), 3000)

    def test_github_wrapper_paginates_and_skips_pull_requests(self):
        pages = json.dumps([[{'number': 1}], [{'number': 2, 'pull_request': {}}]])
        github = watch.GitHub('owner/S1API', api=lambda *args, **kwargs: pages)
        self.assertEqual([{'number': 1}], github.issues())

    def test_missing_labels_are_created_with_encoded_names(self):
        calls = []

        def api(*args, **kwargs):
            calls.append(args)
            if args[-1].endswith('game%20update%3A%20breaking'):
                raise subprocess.CalledProcessError(1, args)
            return ''
        watch.GitHub('owner/S1API', api).ensure_labels(['game update', 'game update: breaking'])
        self.assertEqual(3, len(calls))
        self.assertIn('name=game update: breaking', calls[-1])


class WorkflowTests(unittest.TestCase):
    def test_writes_are_limited_to_the_scheduled_upstream_job(self):
        workflow = (ROOT / '.github/workflows/game-update-watch.yml').read_text(encoding='utf-8')
        self.assertIn("if: github.repository == 'ifBars/S1API' && (github.event_name == 'schedule' "
                      "|| github.event_name == 'workflow_dispatch')", workflow)
        self.assertIn('needs: test', workflow)
        self.assertIn('persist-credentials: false', workflow)
        self.assertNotIn('pull_request_target', workflow)

    def test_refresh_rerenders_without_recording_pending_builds(self):
        f3 = build('0.4.8f3', 'a3' * 20, 'a2' * 20)
        issue = issue_for(update([f3]))
        f4 = watch.Build('alternate-beta', 'a4' * 20, 'a3' * 20, '2026-12-04', '0.4.8f4', '0.4.8')
        f9 = watch.Build('alternate-beta', 'c1' * 20, 'a4' * 20, '2026-12-09', '0.4.9f1', '0.4.9')
        history = [watch.Build('alternate-beta', 'a3' * 20, 'a2' * 20, '2026-12-03', '0.4.8f3',
                               '0.4.8'), f4, f9]
        with tempfile.TemporaryDirectory() as reports, \
                patch.dict(os.environ, {'GH_REPO': 'owner/S1API', 'WATCH_DRY_RUN': 'true',
                                        'WATCH_BRANCH': 'alternate-beta', 'WATCH_FROM': '',
                                        'WATCH_REFRESH': 'true', 'WATCH_MOD_REF': '',
                                        'WATCH_REPORT_DIR': reports}), \
                patch('builtins.print'), \
                patch.object(watch.GitHub, 'issues', return_value=[issue]), \
                patch.object(watch.GitHub, 'pull_for', return_value=None), \
                patch.object(watch, 'ModSources'), \
                patch.object(watch, 'run', return_value=''), \
                patch.object(watch, 'history', return_value=history), \
                patch.object(watch, 'analyze_range', return_value=analysis()) as analyze, \
                patch.object(watch, 'pending_builds', return_value=[f4, f9]), \
                patch.object(watch, 'sync_series', return_value='updated') as sync:
            watch.main()
        (call,) = sync.call_args_list
        synced = call.args[1]
        self.assertEqual(('0.4.8', []), (synced.series, synced.new))
        self.assertEqual(['0.4.8f3'], [b.label for b in synced.builds])
        # The whole-version report ends at the recorded build, not at the pending f4.
        self.assertEqual('a3' * 20, analyze.call_args.args[-1])
        self.assertEqual('a3' * 20, synced.context.revision)

    def test_refresh_cannot_be_combined_with_replay(self):
        env = {'GH_REPO': 'owner/S1API', 'WATCH_DRY_RUN': 'true', 'WATCH_BRANCH': 'alternate-beta',
               'WATCH_FROM': 'abc1234', 'WATCH_REFRESH': 'true', 'WATCH_MOD_REF': ''}
        with patch.dict(os.environ, env), patch.object(watch, 'GitHub') as github, \
                self.assertRaises(SystemExit):
            watch.main()
        github.assert_not_called()

    def test_branch_filtered_run_keeps_the_newest_tracked_build(self):
        beta7 = build('0.4.8f7', 'b7' * 20, 'b6' * 20)
        issue = issue_for(update([beta7]))
        live6 = watch.Build('alternate', 'l6' * 20, 'l5' * 20, '2026-12-06', '0.4.8f6', '0.4.8')
        histories = {
            'alternate': [live6],
            'alternate-beta': [watch.Build('alternate-beta', 'b7' * 20, 'b6' * 20, '2026-12-07',
                                           '0.4.8f7', '0.4.8')],
        }
        with tempfile.TemporaryDirectory() as reports, \
                patch.dict(os.environ, {'GH_REPO': 'owner/S1API', 'WATCH_DRY_RUN': 'true',
                                        'WATCH_BRANCH': 'alternate', 'WATCH_FROM': '',
                                        'WATCH_REFRESH': 'false', 'WATCH_MOD_REF': '',
                                        'WATCH_REPORT_DIR': reports}), \
                patch('builtins.print'), \
                patch.object(watch.GitHub, 'issues', return_value=[issue]), \
                patch.object(watch.GitHub, 'pull_for', return_value=None), \
                patch.object(watch, 'ModSources'), \
                patch.object(watch, 'run', return_value=''), \
                patch.object(watch, 'history', side_effect=lambda branch, *_: histories[branch]), \
                patch.object(watch, 'analyze_range', return_value=analysis()), \
                patch.object(watch, 'pending_builds', return_value=[live6]), \
                patch.object(watch, 'sync_series', return_value='updated') as sync:
            watch.main()
        synced = sync.call_args.args[1]
        self.assertEqual(['0.4.8f6'], [b.label for b in synced.new])
        self.assertEqual('0.4.8f7', synced.latest.label)
        self.assertEqual('alternate-beta', synced.context.branch)

    def test_lost_state_marker_fails_instead_of_reposting(self):
        issue = {'number': 5, 'state': 'open', 'user': BOT,
                 'body': watch.issue_marker(ARCHIVE, '0.4.8') + '\nedited by hand'}
        self.assertIsNone(watch.parse_state(issue['body']))
        with tempfile.TemporaryDirectory() as reports, \
                patch.dict(os.environ, {'GH_REPO': 'owner/S1API', 'WATCH_DRY_RUN': 'true',
                                        'WATCH_BRANCH': '', 'WATCH_FROM': '',
                                        'WATCH_REPORT_DIR': reports}), \
                patch.object(watch.GitHub, 'issues', return_value=[issue]), \
                patch.object(watch, 'ModSources'), \
                patch.object(watch, 'run', return_value=''), \
                patch.object(watch, 'history', return_value=[]), \
                patch.object(watch, 'pending_builds',
                             return_value=[watch.Build('alternate-beta', 'r', 'p', 'd', '0.4.8f3', '0.4.8')]):
            with self.assertRaises(SystemExit):
                watch.main()


if __name__ == '__main__':
    unittest.main()
