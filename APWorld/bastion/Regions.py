from __future__ import annotations


from BaseClasses import Region

from .Data import APDATA

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

def create_and_connect_regions(world: BastionWorld) -> None:
    create_all_regions(world)
    connect_regions(world)

def create_all_regions(world: BastionWorld) -> None:
    
    regions = []
    
    for region in APDATA["regions"]:
        regions.append(Region(region["name"], world.player, world.multiworld))
    
    world.multiworld.regions += regions
    
def connect_regions(world: BastionWorld) -> None:
    
    for entrance in APDATA["entrances"]:
        source_region = world.get_region(entrance["source"])
        destination_region = world.get_region(entrance["destination"])
        source_region.connect(destination_region, entrance["name"])
