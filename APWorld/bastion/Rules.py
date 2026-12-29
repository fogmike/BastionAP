from __future__ import annotations

import json

from rule_builder.rules import And,Has,HasGroup,HasGroupUnique,CanReachRegion

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

def set_all_rules(world: BastionWorld) -> None:
    set_all_entrance_rules(world)
    set_all_location_rules(world)
    set_completion_condition(world)
    
def set_all_entrance_rules(world: BastionWorld) -> None:
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    
    for entrance in apdata["entrances"]:
        entrance_object = world.get_entrance(entrance["name"])
        rules = []
        for rule in entrance["rules"]:
            rules.append(world.rule_from_dict(rule))
        world.set_rule(entrance_object, And(*rules))
    
def set_all_location_rules(world: BastionWorld) -> None:
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    
    for entry in apdata["rules"]:
        rules = []
        for rule in entry["rules"]:
            rules.append(world.rule_from_dict(rule))
        for location in entry["locations"]:
            location_object = world.get_location(location)
            world.set_rule(location_object, And(*rules))
    
def set_completion_condition(world: ManicMinersWorld) -> None:
    world.set_completion_rule(CanReachRegion("The Monument"))
