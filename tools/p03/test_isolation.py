"""Run with python -m unittest discover -s tools/p03 on Windows."""
from pathlib import Path
import unittest
from unittest.mock import Mock, patch

from measure import EXE, IsolationAudit
from verify import valid_audit, valid_cycles, valid_profiles


class IsolationTests(unittest.TestCase):
    def setUp(self):
        self.audit = IsolationAudit()
        self.audit.existing = {110}
        self.host = Mock(pid=200)
        self.host.exe.return_value = str(EXE)
        self.host.create_time.return_value = 10
        self.webview = Mock(pid=210)
        self.webview.create_time.return_value = 11
        self.webview.name.return_value = 'msedgewebview2.exe'
        self.profile = Path('C:/Test Profile')
        self.args = ['--user-data-dir=C:/Test Profile/webview/EBWebView']

    def test_reject_wrong_profile_or_older_process(self):
        for args in ([], ['--user-data-dir=C:/Other/webview/EBWebView']):
            with self.assertRaises(RuntimeError):
                self.audit.check(self.webview, self.host, self.profile, args)
        self.webview.pid = 110
        with self.assertRaises(RuntimeError):
            self.audit.check(self.webview, self.host, self.profile, self.args)
        self.assertFalse(self.audit.checked)

    def test_verify_binary_and_profile(self):
        self.audit.check(self.host, self.host, self.profile, [])
        self.audit.check(self.webview, self.host, self.profile, self.args)
        self.assertEqual(len(self.audit.checked), 2)
        self.webview.name.return_value = 'other.exe'
        with self.assertRaises(RuntimeError):
            self.audit.check(self.webview, self.host, self.profile, self.args)

    def test_distinct_rss_and_uss_peaks_with_multiple_utilities(self):
        roles = ['host', 'browser', 'renderer', 'utility', 'utility']
        self.audit.checked = set(range(len(roles)))
        self.audit.record([dict(role=r, rss=10, uss=4) for r in roles], True)
        self.audit.record([dict(role=r, rss=8, uss=6) for r in roles], False)
        report = self.audit.report()
        self.assertEqual(report['peakTreeUss'], 30)
        row = dict(isolation=report, peak_tree_rss=50,
                   rss_at_peak=dict(host=10, browser=10, renderer=10, utility=20))
        self.assertTrue(valid_audit(row))
        row['rss_at_peak']['utility'] = 10
        self.assertFalse(valid_audit(row))

    @patch('verify.valid_audit', return_value=True)
    def test_reject_duplicate_profile_or_incomplete_page(self, _audit):
        rows = [dict(case=case, memory=policy, args=args, confirmedLow=policy == 'low',
                     cards=40 if case == 'games' else 0)
                for case in ('empty', 'games')
                for policy, args in (('default', ''), ('low', ''), ('low', '--disable-gpu'))]
        self.assertTrue(valid_profiles(rows))
        self.assertFalse(valid_profiles(rows[:-1] + [rows[0]]))
        rows[-1]['cards'] = 1
        self.assertFalse(valid_profiles(rows))

    def test_reject_missing_restore_or_incorrect_minimized_median(self):
        phase = dict(rssBytes=[100] * 15, ussBytes=[50] * 15, medianRss=100, medianUss=50)
        rows = [dict(policy=policy, targets=changes, verifiedProcesses=7,
                     before=phase, minimized=phase, restored=phase)
                for policy, changes in [('control', []), ('default', ['low', 'normal'])]
                for _ in range(3)]
        self.assertTrue(valid_cycles(rows))
        rows[-1]['targets'] = ['low']
        self.assertFalse(valid_cycles(rows))
        rows[-1]['targets'] = ['low', 'normal']
        rows[0]['minimized'] = dict(phase, medianRss=0)
        self.assertFalse(valid_cycles(rows))
