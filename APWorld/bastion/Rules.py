from __future__ import annotations


from rule_builder.rules import And,Has,HasGroup,HasGroupUnique,CanReachRegion

from .Data import APDATA

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

def set_all_rules(world: BastionWorld) -> None:
    set_all_entrance_rules(world)
    set_all_location_rules(world)
    set_completion_condition(world)
    
def set_all_entrance_rules(world: BastionWorld) -> None:
    for entrance in APDATA["entrances"]:
        entrance_object = world.get_entrance(entrance["name"])
        rules = []
        for rule in entrance["rules"]:
            rules.append(world.rule_from_dict(rule))
        world.set_rule(entrance_object, And(*rules))
    
def set_all_location_rules(world: BastionWorld) -> None:
    rules = {}
    for entry in APDATA["rules"]:
        for location in entry["locations"]:
            location_object = world.get_location(location)
            if location_object not in rules:
                rules[location_object] = []
            for rule in entry["rules"]:
                rules[location_object].append(world.rule_from_dict(rule))
    for location_object in rules:
        if len(rules[location_object]) > 0:
            world.set_rule(location_object, And(*rules[location_object]))
    
def set_completion_condition(world: BastionWorld) -> None:
    world.set_completion_rule(CanReachRegion("The Monument"))
