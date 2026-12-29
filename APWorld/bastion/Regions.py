from __future__ import annotations

import json

from BaseClasses import Region

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

def create_and_connect_regions(world: BastionWorld) -> None:
    create_all_regions(world)
    connect_regions(world)

def create_all_regions(world: BastionWorld) -> None:
    
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    
    regions = []
    
    for region in apdata["regions"]:
        regions.append(Region(region["name"], world.player, world.multiworld))
    
    world.multiworld.regions += regions
    
def connect_regions(world: BastionWorld) -> None:
    
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    
    for entrance in apdata["entrances"]:
        source_region = world.get_region(entrance["source"])
        destination_region = world.get_region(entrance["destination"])
        source_region.connect(destination_region, entrance["name"])
