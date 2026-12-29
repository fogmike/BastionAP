from dataclasses import dataclass

from Options import PerGameCommonOptions, OptionGroup, Toggle

class ShuffleShield(Toggle):
    """
    If this is enabled, the Bullhead Shield will be shuffled into the multiworld. 
    If disabled, you will have it unlocked from the start. 
    Note that the Bullhead Shield is not counted as a Weapon in logic, despite the ability to Counter.
    """
    
    display_name = "Shuffle Shield"

class ShuffleRoll(Toggle):
    """
    If this is enabled, the ability to Roll will be shuffled into the multiworld. This includes the aerial recovery roll when you are knocked into the sky. 
    If disabled, you will have it unlocked from the start. 
    Note that the Roll is not counted as a Weapon in logic, despite the ability to do small amounts of damage.
    """
    
    display_name = "Shuffle Roll"

@dataclass
class BastionOptions(PerGameCommonOptions):
    shuffle_shield: ShuffleShield
    shuffle_roll: ShuffleRoll

option_groups = [
    OptionGroup(
        "Abilities",
        [ShuffleShield,ShuffleRoll]
    ),
]