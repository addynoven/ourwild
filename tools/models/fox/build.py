import os
import sys

sys.dont_write_bytecode = True
here = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [here, os.path.join(here, "..", "common"), os.path.join(here, "..", "..", "common")]

import animal_build

import fox

animal_build.run(fox, (fox.FOX,), (6000, 1700, 400))
