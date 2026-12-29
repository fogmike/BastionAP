from __future__ import annotations

import json

from BaseClasses import Item, ItemClassification

from typing import TYPE_CHECKING
if TYPE_CHECKING:    
    from .World import BastionWorld

class BastionItem(Item):
    game = "Bastion"

ITEM_NAME_TO_ID = {

}

ITEM_GROUPS = {

}

DEFAULT_ITEM_CLASSIFICATIONS = {

}

with open("worlds/bastion/apdata.json", "r") as file:
    apdata = json.load(file)

for item in apdata["items"]:
    ITEM_NAME_TO_ID[item["name"]] = item["id"]
    if item["default_classification"] == "progression":
        classification = ItemClassification.progression
    elif item["default_classification"] == "useful":
        classification = ItemClassification.useful
    elif item["default_classification"] == "trap":
        classification = ItemClassification.trap
    else:
        classification = ItemClassification.filler
    DEFAULT_ITEM_CLASSIFICATIONS[item["name"]] = classification
    for group in item["groups"]:
        if group in ITEM_GROUPS:
            ITEM_GROUPS[group].add(item["name"])
        else:
            ITEM_GROUPS[group] = {item["name"]}

def get_random_filler_item_name(world: BastionWorld) -> str:
    return "5 Fragments"
    
def create_item_with_correct_classification(world: BastionWorld, name: str) -> BastionItem:
    classification = DEFAULT_ITEM_CLASSIFICATIONS[name]
    return BastionItem(name, classification, ITEM_NAME_TO_ID[name], world.player)
    
def create_all_items(world: BastionWorld) -> None:
    
    itempool: list[Item] = []
    
    with open("worlds/bastion/apdata.json", "r") as file:
        apdata = json.load(file)
    
    for item in apdata["items"]:
        if item["category"] in ["Weapon","Secret Skill","Memento","Spirit","Idol","Level","Building"]:
            itempool.append(world.create_item(item["name"]))
        elif item["category"] == "Upgrade Component":
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
        elif item["category"] == "Core":
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
        elif item["category"] == "Money":
            itempool.append(world.create_item(item["name"]))
            itempool.append(world.create_item(item["name"]))
        elif item["category"] == "Shield":
            if world.options.shuffle_shield.value == 1:
                itempool.append(world.create_item(item["name"]))
            else:
                world.push_precollected(world.create_item(item["name"]))
        elif item["category"] == "Roll":
            if world.options.shuffle_roll.value == 1:
                itempool.append(world.create_item(item["name"]))
            else:
                world.push_precollected(world.create_item(item["name"]))
            
    
    number_of_items = len(itempool)
    number_of_unfilled_locations = len(world.multiworld.get_unfilled_locations(world.player))
    needed_number_of_filler_items = number_of_unfilled_locations - number_of_items
    itempool += [world.create_filler() for _ in range(needed_number_of_filler_items)]

    world.multiworld.itempool += itempool
