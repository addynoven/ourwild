import os
import sys

sys.dont_write_bytecode = True
here = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [here, os.path.join(here, "..", "common"), os.path.join(here, "..", "..", "common")]

import animal_build

import deer

animal_build.run(deer, (deer.DOE, deer.stag_spec()), (7000, 2000, 500))
