from __future__ import annotations

import json

from BaseClasses import Location

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

class BastionLocation(Location):
    game = "Bastion"
    
LOCATION_NAME_TO_ID = {

}

LOCATION_GROUPS = {

}

with open("worlds/bastion/apdata.json", "r") as file:
    apdata = json.load(file)

for location in apdata["locations"]:
    LOCATION_NAME_TO_ID[location["name"]] = location["id"]
    for group in location["groups"]:
        if group in LOCATION_GROUPS:
            LOCATION_GROUPS[group].add(location["name"])
        else:
            LOCATION_GROUPS[group] = {location["name"]}

def get_location_names_with_ids(location_names: list[str]) -> dict[str, int | None]:
    return {location_name: LOCATION_NAME_TO_ID[location_name] for location_name in location_names}

def create_all_locations(world: BastionWorld) -> None:
    
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    
    for location in apdata["locations"]:
        region = world.get_region(location["region"])
        region.add_locations(get_location_names_with_ids([location["name"]]), BastionLocation)
