"""The mix and the sorting of tools/maker.py, without the game: python3 -I tools/check/test_maker.py"""
import json, pathlib, random, sys, unittest

sys.path.append(str(pathlib.Path(__file__).resolve().parents[1]))
import maker


class Mix(unittest.TestCase):
    def setUp(self):
        self.rows = maker.scenes()

    def many(self, count):
        return maker.pick(self.rows, {'next': 1, 'made': {}}, count, random.Random(1))

    def test_one_of_each_sort_first(self):
        sorts = {r['id']: r['sort'] for r in self.rows}
        count = len(set(sorts.values()))
        self.assertEqual(len({sorts[j['scene']] for j in self.many(count)}), count)

    def test_only_mixes_that_make_sense(self):
        for job in self.many(600):
            if job['season'] == 'Winter':
                self.assertNotIn(job['stage'], ('forage',))
                self.assertNotIn(job['arg'], ('Bear', 'Duck', 'boat-row'))
            if job['stage'].startswith('cave'):
                self.assertEqual(job['weather'], 'clear')

    def test_every_scene_and_season_comes(self):
        jobs = self.many(1500)
        self.assertEqual({j['scene'] for j in jobs}, {r['id'] for r in self.rows})
        self.assertEqual({j['season'] for j in jobs}, {'Spring', 'Summer', 'Autumn', 'Winter'})

    def test_least_shown_is_taken(self):
        table = {'next': 1, 'made': {}}
        for row in self.rows:
            if row['id'] != 'ruin':
                table['made'][maker.key(row['id'], 'Valley', 'Summer', 'clear', 12)] = {'ok': 3, 'failed': 0}
        self.assertEqual(maker.pick(self.rows, table, 1, random.Random(1))[0]['scene'], 'ruin')

    def test_an_ad_scene_has_its_start_alone(self):
        table = {'next': 1, 'made': {}}
        for seed in range(40):
            jobs = maker.batch(self.rows, table, 6, random.Random(seed))
            self.assertTrue(jobs)
            if any(j['stage'] == 'ad' for j in jobs):
                self.assertEqual(len(jobs), 1)


class Sorting(unittest.TestCase):
    row = {'subject': .01, 'near': .3, 'allow': ['only fog']}

    def place(self, **view):
        return {'ok': True, 'views': [{'name': 'wide', 'subject': .05, 'near': 0, **view}]}

    def test_reasons(self):
        self.assertIsNone(maker.reason(self.row, self.place(), ['only fog']))
        self.assertEqual(maker.reason(self.row, None, []), 'the game ended before it')
        self.assertIn('too small', maker.reason(self.row, self.place(subject=0), []))
        self.assertIn('hidden', maker.reason(self.row, {**self.place(), 'seen': .2}, []))
        self.assertIsNone(maker.reason(self.row, {**self.place(), 'seen': .9}, []))
        self.assertIn('blocked', maker.reason(self.row, self.place(near=.5), []))
        self.assertEqual(maker.reason(self.row, self.place(), ['nothing to see']), 'too flat')
        self.assertEqual(maker.reason(self.row, {'ok': False, 'why': 'burnt out'}, []), 'burnt out')


if __name__ == '__main__':
    unittest.main()
