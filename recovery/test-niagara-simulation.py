"""Integration checks against locally extracted game data; no game data is shipped."""
import importlib.util
import json
import unittest
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('simulation', ROOT / 'work/FortniteObj/FortniteObj.niagara_sim.py')
sim = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sim)
ASSETS = ROOT / 'recovery/miku-effects-systems'


def objects(name):
    return json.loads((ASSETS / ('NS_Emote_JadeTowelGloss_' + name + '.json')).read_text())


class NiagaraChecks(unittest.TestCase):
    def test_all_authored_programs_decode(self):
        count = 0
        for name in ('Number', 'Ready', 'Burstlight', 'Searchlight'):
            for obj in objects(name):
                if obj['Type'] == 'NiagaraScript':
                    sim.vm.decode(obj['Properties']['CachedScriptVM'])
                    count += 1
        self.assertEqual(count, 56)

    def test_notify_mesh_selection_and_particle_lifetime(self):
        for index in range(3):
            system = sim.Simulation(objects('Number'), {'User.MeshInt': index})
            first = system.step()
            number = next(iter(first['number'].values()))
            self.assertEqual(number['MeshIndex'], [index])
            self.assertAlmostEqual(number['Lifetime'][0], 1)
            for _ in range(35):
                last = system.step()
            self.assertEqual(last['number'], {})
            self.assertIn('Missing vector field payload', system.errors['particle001'])

    def test_spawn_counts_and_finite_samples(self):
        expected = {'Ready': {'Box': 40}, 'Burstlight': {'Burst_StageLights': 6, 'Burst_Ring': 1}}
        for name, peaks_expected in expected.items():
            system = sim.Simulation(objects(name))
            peaks = {}
            for _ in range(90):
                for emitter, rows in system.step().items():
                    peaks[emitter] = max(peaks.get(emitter, 0), len(rows))
            self.assertEqual(system.errors, {})
            for emitter, count in peaks_expected.items():
                self.assertEqual(peaks[emitter], count)

    def test_single_sample_curves_with_infinite_range(self):
        program = sim.vm.Program({'ByteCode': {'Data': [0]}}, {'curve': {
            'Type': 'NiagaraDataInterfaceCurve', 'Properties': {'ShaderLUT': [2.5], 'LUTInvTimeRange': 'Infinity'}}})
        function = {'OwnerName': 'curve', 'Name': 'SampleCurve', 'NumOutputs': 1}
        for time in (-100, 0, 100):
            self.assertEqual(program.external(function, [sim.vm.bits(time)]), [sim.vm.bits(2.5)])

    def test_fractional_and_negative_float_array_values(self):
        program=sim.vm.Program({'ByteCode':{'Data':[0]}},{'array':{'Type':'NiagaraDataInterfaceArrayFloat','Properties':{'FloatData':[.48,-2.]}}})
        function={'OwnerName':'array','Name':'Get','NumOutputs':1}
        for index,expected in enumerate((.48,-2.)):
            self.assertAlmostEqual(sim.vm.floating(program.external(function,[0,index])[0]),expected,places=6)

    def test_vector_field_interpolation_tiling_and_validation(self):
        props={'SizeX':2,'SizeY':1,'SizeZ':1,'Bounds':{'Min':{'X':0,'Y':0,'Z':0},'Max':{'X':2,'Y':1,'Z':1}}}
        field=sim.vm.VectorField(props,struct.pack('<8e',1,2,3,0,3,4,5,0))
        self.assertEqual(field.sample((1,.5,.5),(False,False,False)),[2,3,4])
        self.assertEqual(field.sample((2.5,.5,.5),(True,False,False)),[1,2,3])
        self.assertEqual(field.sample((-100,.5,.5),(False,False,False)),[1,2,3])
        with self.assertRaises(sim.vm.NiagaraError):sim.vm.VectorField(props,b'')

    def test_all_miku_emitters_with_authored_vector_field(self):
        directory=ROOT/'recovery/miku-vector-field'
        field=sim.vm.VectorField(json.loads((directory/'field.json').read_text())['Properties'],(directory/'field.bin').read_bytes())
        for name in ('Number','Ready','Burstlight','Searchlight'):
            system=sim.Simulation(objects(name),vector_fields={'/Niagara/VectorFields/Assets/TilingCurl32':field})
            for _ in range(165):system.step()
            self.assertEqual(system.errors,{},name)

    def test_limits_and_truncated_program(self):
        for fps in (0, 241):
            with self.assertRaises(sim.vm.NiagaraError):
                sim.Simulation(objects('Number'), fps=fps)
        with self.assertRaises(sim.vm.NiagaraError):
            sim.vm.decode({'ByteCode': {'Data': [1, 0]}})
        system = sim.Simulation(objects('Ready'), max_particles=1)
        for _ in range(30):
            system.step()
        self.assertTrue(any('limit' in error for error in system.errors.values()))


if __name__ == '__main__':
    unittest.main()
