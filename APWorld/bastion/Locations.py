from __future__ import annotations


from BaseClasses import Location

from .Data import APDATA

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

class BastionLocation(Location):
    game = "Bastion"
    
LOCATION_NAME_TO_ID = {

}

LOCATION_GROUPS = {

}

for location in APDATA["locations"]:
    LOCATION_NAME_TO_ID[location["name"]] = location["id"]
    for group in location["groups"]:
        if group in LOCATION_GROUPS:
            LOCATION_GROUPS[group].add(location["name"])
        else:
            LOCATION_GROUPS[group] = {location["name"]}

def get_location_names_with_ids(location_names: list[str]) -> dict[str, int | None]:
    return {location_name: LOCATION_NAME_TO_ID[location_name] for location_name in location_names}

def create_all_locations(world: BastionWorld) -> None:
    
    for location in APDATA["locations"]:
        region = world.get_region(location["region"])
        region.add_locations(get_location_names_with_ids([location["name"]]), BastionLocation)
